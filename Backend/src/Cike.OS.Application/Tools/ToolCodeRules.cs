namespace Cike.OS.Application.Tools;

public static class ToolCodeRules
{
    public static bool IsValid(string? code)
    {
        return !string.IsNullOrEmpty(code)
            && code.Length <= 64
            && code != "."
            && !code.Contains("..")
            && !Path.IsPathRooted(code)
            && code.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    public static void EnsureValid(string code, string fieldName)
    {
        if (!IsValid(code))
        {
            throw new UserFriendlyException($"{fieldName}不能包含路径分隔符或非法文件名字符。");
        }
    }
}
