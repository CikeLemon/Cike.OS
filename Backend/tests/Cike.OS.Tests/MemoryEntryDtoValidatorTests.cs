using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Application.Memories.Validators;
using Cike.OS.Domain.Shared.Enums;
using FluentValidation.TestHelper;
using Xunit;

namespace Cike.OS.Tests;

public class MemoryEntryDtoValidatorTests
{
    private readonly CreateMemoryEntryDtoValidator _createValidator = new();
    private readonly UpdateMemoryEntryDtoValidator _updateValidator = new();

    private static CreateMemoryEntryDto ValidCreate(string content = "用户喜欢先看例子") => new()
    {
        AgentId = 1,
        Type = MemoryType.Fact,
        Content = content,
    };

    [Fact]
    public void Create_Valid_HasNoErrors()
    {
        _createValidator.TestValidate(ValidCreate()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Create_UnknownAgent_HasError()
    {
        var dto = ValidCreate();
        dto.AgentId = 0;
        _createValidator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.AgentId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void Create_InvalidType_HasError(int type)
    {
        var dto = ValidCreate();
        dto.Type = (MemoryType)type;
        _createValidator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Type);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_EmptyContent_HasError(string content)
    {
        _createValidator.TestValidate(ValidCreate(content)).ShouldHaveValidationErrorFor(x => x.Content);
    }

    [Fact]
    public void Create_TooLongContent_HasError_BoundaryAllowed()
    {
        _createValidator.TestValidate(ValidCreate(new string('长', 2001))).ShouldHaveValidationErrorFor(x => x.Content);
        _createValidator.TestValidate(ValidCreate(new string('长', 2000))).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Update_SameRules_AsCreate_ExceptAgent()
    {
        var dto = new UpdateMemoryEntryDto { Type = MemoryType.Feedback, Content = "部署前先跑测试" };
        _updateValidator.TestValidate(dto).ShouldNotHaveAnyValidationErrors();

        dto.Type = (MemoryType)42;
        _updateValidator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Type);

        dto.Type = MemoryType.Feedback;
        dto.Content = new string('长', 2001);
        _updateValidator.TestValidate(dto).ShouldHaveValidationErrorFor(x => x.Content);
    }
}
