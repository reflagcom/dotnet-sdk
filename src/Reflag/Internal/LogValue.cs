namespace Reflag.Internal;

internal static class LogValue
{
    // Strips line breaks so caller-provided values can't forge extra log lines.
    public static string Sanitize(string value) =>
        value.Replace("\r", string.Empty).Replace("\n", string.Empty);
}
