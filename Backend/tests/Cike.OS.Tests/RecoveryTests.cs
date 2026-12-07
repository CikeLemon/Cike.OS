using Cike.Data.Domain.Repositories;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Runtime;
using Cike.Uow;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Tests;

/// <summary>服务启动时的恢复：上次停在「进行中」的消息被标为失败，并且这个结果确实写进了数据库。</summary>
public class RecoveryTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    [Fact]
    public async Task Recover_MarksInterruptedMessagesFailed_AndChangesPersist()
    {
        await host.EnsureDatabaseAsync();

        long messageId;
        long waitingId;
        using (var scope = host.Services.CreateScope())
        {
            var conversations = scope.ServiceProvider.GetRequiredService<IRepository<Conversation, long>>();
            var messages = scope.ServiceProvider.GetRequiredService<IRepository<ConversationMessage, long>>();
            var conversation = Conversation.Create("recovery-user", "被中断的会话");
            await conversations.InsertAsync(conversation);

            var interrupted = ConversationMessage.Create(conversation.Id, 1, 1, "glm-4");
            var waiting = ConversationMessage.Create(conversation.Id, 2, 1, "glm-4");
            waiting.WaitForApproval();
            await messages.InsertManyAsync([interrupted, waiting]);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();

            messageId = interrupted.Id;
            waitingId = waiting.Id;
        }

        await host.Services.GetRequiredService<ConversationRecoveryService>().RecoverAsync();

        using var verify = host.Services.CreateScope();
        var repository = verify.ServiceProvider.GetRequiredService<IRepository<ConversationMessage, long>>();
        var failed = await repository.FindAsync(messageId);
        var kept = await repository.FindAsync(waitingId);

        Assert.Equal(ConversationMessageStatus.Failed, failed!.Status);
        Assert.Contains("服务重启", failed.ErrorMessage);
        // 等待确认的消息不受影响：用户仍然可以提交决定
        Assert.Equal(ConversationMessageStatus.WaitingApproval, kept!.Status);
    }
}
