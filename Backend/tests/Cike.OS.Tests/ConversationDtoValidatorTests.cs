using Cike.OS.Application.Conversations.Validators;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Tests.Infrastructure;
using FluentValidation.TestHelper;
using Microsoft.Extensions.AI;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>会话输入校验（FluentValidation 只在 HTTP 管线跑，这里用 TestValidate 直接验证规则）。</summary>
public class ConversationDtoValidatorTests
{
    private readonly SendConversationMessageDtoValidator _send = new();
    private readonly CreateConversationDtoValidator _create = new();
    private readonly UpdateConversationDtoValidator _update = new();

    private static SendConversationMessageDto Valid(Action<SendConversationMessageDto>? mutate = null)
    {
        var dto = new SendConversationMessageDto { Text = "hi", ModelProviderId = 1, ModelName = "gpt-4o" };
        mutate?.Invoke(dto);
        return dto;
    }

    [Fact]
    public void Send_Valid_Passes()
    {
        TestValidationResult<SendConversationMessageDto>? result = _send.TestValidate(Valid(x => x.ReasoningEffort = ReasoningEffort.Low));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Send_RejectsTextTooLong_BothEmpty_TooManyFiles_DuplicateOrZeroFileIds_BadModel_BadEffort()
    {
        _send.TestValidate(Valid(x => x.Text = new string('a', SendConversationMessageDtoValidator.MaxTextLength + 1)))
            .ShouldHaveValidationErrorFor(x => x.Text);
        _send.TestValidate(Valid(x => x.Text = " "))
            .ShouldHaveValidationErrorFor(x => x.Text);
        _send.TestValidate(Valid(x => x.FileIds = Enumerable.Range(1, SendConversationMessageDtoValidator.MaxFilesPerMessage).Select(i => (long)i).ToList()))
            .ShouldHaveValidationErrorFor(x => x.FileIds);
        _send.TestValidate(Valid(x => x.FileIds = [1, 1]))
            .ShouldHaveValidationErrorFor(x => x.FileIds);
        _send.TestValidate(Valid(x => x.FileIds = [0]))
            .ShouldHaveValidationErrorFor(x => x.FileIds);
        _send.TestValidate(Valid(x => x.ModelProviderId = 0)).ShouldHaveValidationErrorFor(x => x.ModelProviderId);
        _send.TestValidate(Valid(x => x.ModelName = "")).ShouldHaveValidationErrorFor(x => x.ModelName);
        _send.TestValidate(Valid(x => x.ReasoningEffort = (ReasoningEffort)99)).ShouldHaveValidationErrorFor(x => x.ReasoningEffort);
        // 只有文件没有文本合法
        _send.TestValidate(Valid(x => x.Text = null)).ShouldHaveValidationErrorFor(x => x.Text);
        _send.TestValidate(Valid(x =>
        {
            x.Text = null;
            x.FileIds = [1];
        })).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Create_RequiresAgent()
    {
        _create.TestValidate(new CreateConversationDto { AgentId = 0, Text = "hi", ModelProviderId = 1, ModelName = "m" })
            .ShouldHaveValidationErrorFor(x => x.AgentId);
    }

    [Fact]
    public void Update_TitleRequired_AndLimited()
    {
        _update.TestValidate(new UpdateConversationDto { Title = "" }).ShouldHaveValidationErrorFor(x => x.Title);
        _update.TestValidate(new UpdateConversationDto { Title = new string('t', 129) }).ShouldHaveValidationErrorFor(x => x.Title);
        _update.TestValidate(new UpdateConversationDto { Title = "ok" }).ShouldNotHaveAnyValidationErrors();
    }
}
