using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Win11RemoteControl.Models;

public enum LocateParseStatus { Success, NotFound, ParseError }

public record LocateParseResult(LocateParseStatus Status, LocateElementData? Data);

public static class LocateOutputParser
{
    private const string Number = @"[+-]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?";
    private const string Quote = "[\"'“”‘’]";
    private static readonly Regex Pair = new(
        Quote + @"?x" + Quote + @"?\s*[:：=]\s*(?<x>" + Number + @")\s*[,，]\s*(?:" + Quote + @"?y" + Quote + @"?\s*[:：=]\s*)?(?<y>" + Number + @")(?![\w.])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Array = new(
        Quote + @"?(?:coordinate|coordinates|position)" + Quote + @"?\s*[:：]\s*\[\s*(?<x>" + Number + @")\s*[,，]\s*(?<y>" + Number + @")\s*\]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex CoordinateHint = new(
        @"(?:[\""'“”‘’]?\b[xy]\b[\""'“”‘’]?\s*[:：=]|\b(?:coordinate|coordinates|position|click)\b|坐标|定位于|[\(\[]\s*[+-]?(?:\d|\.)+\s*[,，]\s*[+-]?(?:\d|\.)+\s*[\)\]])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static LocateParseResult Parse(string? rawText, int screenWidth, int screenHeight, int originX = 0, int originY = 0)
    {
        if (screenWidth <= 0 || screenHeight <= 0) throw new ArgumentOutOfRangeException(nameof(screenWidth));
        string text = (rawText ?? string.Empty).Trim();
        string unfenced = Regex.Replace(text, @"```(?:[a-zA-Z0-9_-]+)?\s*|```", "").Trim();

        double x = 0, y = 0;
        bool found = TryJson(unfenced, out x, out y);
        if (!found)
        {
            Match match = Pair.Match(unfenced);
            if (!match.Success) match = Array.Match(unfenced);
            found = match.Success &&
                double.TryParse(match.Groups["x"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                double.TryParse(match.Groups["y"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out y) &&
                double.IsFinite(x) && double.IsFinite(y);
        }
        if (!found)
            return new LocateParseResult(CoordinateHint.IsMatch(unfenced) ? LocateParseStatus.ParseError : LocateParseStatus.NotFound, null);

        int nx = Normalize(x), ny = Normalize(y);
        return new LocateParseResult(LocateParseStatus.Success, new LocateElementData
        {
            X = originX + (int)Math.Round(nx / 1000.0 * screenWidth),
            Y = originY + (int)Math.Round(ny / 1000.0 * screenHeight),
            NormalizedX = nx,
            NormalizedY = ny,
            ScreenWidth = screenWidth,
            ScreenHeight = screenHeight
        });
    }

    private static int Normalize(double value)
    {
        if (value >= 0 && value <= 1) value *= 1000;
        return (int)Math.Round(Math.Clamp(value, 0, 1000));
    }

    private static bool TryJson(string text, out double x, out double y)
    {
        x = y = 0;
        int start = text.IndexOf('{');
        int end = text.LastIndexOf('}');
        if (start < 0 || end < start) return false;
        try
        {
            using var doc = JsonDocument.Parse(text.Substring(start, end - start + 1));
            return doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("x", out var px) && px.ValueKind == JsonValueKind.Number && px.TryGetDouble(out x) &&
                doc.RootElement.TryGetProperty("y", out var py) && py.ValueKind == JsonValueKind.Number && py.TryGetDouble(out y) &&
                double.IsFinite(x) && double.IsFinite(y);
        }
        catch (JsonException) { return false; }
    }
}
