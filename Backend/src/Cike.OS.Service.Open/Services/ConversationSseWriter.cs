using System.Text.Json;
using Cike.Core.DependencyInjection;
using Cike.Core.Exceptions;
using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Runtime;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace Cike.OS.Service.Open.Services;

/// <summary>
/// 把一轮运行的事件流写成 SSE（<c>event</c>/<c>data</c> 帧），流结束后（正常 / 失败 / 客户端断开）
/// 调用 finish 落库轮次结果，完成后异步写向量。响应 JSON 沿用框架的 HttpJsonOptions（long → string）。
/// </summary>
public sealed class ConversationSseWriter(IOptions<JsonOptions> jsonOptions, ILogger<ConversationSseWriter> logger) : ISingletonDependency
{
    public async Task WriteAsync(
        HttpContext httpContext,
        object started,
        AgentRun run,
        Func<ConversationMessageStatus, string?, Task> finish,
        IVectorIndexer vectorIndexer,
        CancellationToken cancellationToken)
    {
        var response = httpContext.Response;
        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";

        await WriteFrameAsync(response, "started", started, cancellationToken);

        var status = ConversationMessageStatus.Completed;
        string? error = null;
        try
        {
            await foreach (var @event in run.Events.WithCancellation(cancellationToken))
            {
                switch (@event)
                {
                    case TurnRunEvent.Notice notice:
                        await WriteFrameAsync(response, "notice", new { message = notice.Message }, cancellationToken);
                        break;
                    case TurnRunEvent.Text text:
                        await WriteFrameAsync(response, "text", new { messageId = run.TurnId, delta = text.Delta }, cancellationToken);
                        break;
                    case TurnRunEvent.Reasoning reasoning:
                        await WriteFrameAsync(response, "reasoning", new { messageId = run.TurnId, delta = reasoning.Delta }, cancellationToken);
                        break;
                    case TurnRunEvent.ToolCall call:
                        await WriteFrameAsync(response, "tool_call", new { callId = call.CallId, name = call.Name, arguments = call.Arguments }, cancellationToken);
                        break;
                    case TurnRunEvent.ToolResult result:
                        await WriteFrameAsync(response, "tool_result", new { callId = result.CallId, durationMs = result.DurationMs }, cancellationToken);
                        break;
                    case TurnRunEvent.Error failure:
                        await WriteFrameAsync(response, "error", new { messageId = run.TurnId, message = failure.Message }, cancellationToken);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 客户端断开（停止）或请求被取消：已生成的内容照存，轮次标已取消
            status = ConversationMessageStatus.Cancelled;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Conversation turn {TurnId} failed.", run.TurnId);
            status = ConversationMessageStatus.Failed;
            error = exception is UserFriendlyException ? exception.Message : "模型调用失败：" + exception.Message;
        }

        // 先落库再发结束帧：前端收到结束帧会立刻拉历史，顺序反了会读到「进行中」；落库失败也要给前端一个结束帧，不能让它一直卡在生成中
        try
        {
            await finish(status, error);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Conversation turn {TurnId} could not be persisted.", run.TurnId);
            status = ConversationMessageStatus.Failed;
            error = "轮次结果保存失败，请刷新后重试。";
        }

        if (status == ConversationMessageStatus.Completed)
        {
            await WriteFrameAsync(response, "done", new { messageId = run.TurnId }, CancellationToken.None);
            _ = vectorIndexer.IndexTurnAsync(run.TurnId).ContinueWith(
                task => logger.LogWarning(task.Exception, "Vector indexing failed for turn {TurnId}.", run.TurnId),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
        else if (error != null)
        {
            await TryWriteFrameAsync(response, "error", new { messageId = run.TurnId, message = error });
        }
    }

    private async Task WriteFrameAsync(HttpResponse response, string @event, object data, CancellationToken cancellationToken)
    {
        await response.WriteAsync($"event: {@event}\ndata: {JsonSerializer.Serialize(data, jsonOptions.Value.SerializerOptions)}\n\n", cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }

    private async Task TryWriteFrameAsync(HttpResponse response, string @event, object data)
    {
        try
        {
            await WriteFrameAsync(response, @event, data, CancellationToken.None);
        }
        catch (ObjectDisposedException)
        {
            // 连接已断开，忽略
        }
    }
}
