using System.Text.Json;

var cases = new (string Input, int X, int Y, int Nx, int Ny)[]
{
    ("```json\n{\"x\":16,367}\n```", 41, 528, 16, 367),
    ("```json\n{\"x\":0.02,\"y\":717}\n```", 51, 1032, 20, 717),
    ("```json\n{\"x\":577,118}\n```", 1477, 170, 577, 118),
    ("```json\n{\"x\":0.171,\"y\":787}\n```", 438, 1133, 171, 787),
    ("```json\n{\"x\":852,273}\n```", 2181, 393, 852, 273),
    ("{\"x\":500,\"y\":572}", 1280, 824, 500, 572),
    ("Result: {\"x\":500,\"y\":250} done.", 1280, 360, 500, 250),
    ("{'x': 500, 'y': 250}", 1280, 360, 500, 250),
    ("{“x”：500，“y”：250}", 1280, 360, 500, 250),
    ("{\"x\":0.5,\"y\":0.25}", 1280, 360, 500, 250),
    ("{\"x\":-5,\"y\":1200}", 0, 1440, 0, 1000),
    ("click(x=0.5, y=0.25)", 1280, 360, 500, 250),
    ("{\"coordinate\":[0.5,0.25]}", 1280, 360, 500, 250),
};

foreach (var c in cases)
{
    var result = LocateOutputParser.Parse(c.Input, 2560, 1440);
    var d = result.Data;
    if (result.Status != LocateParseStatus.Success || d is null || d.X != c.X || d.Y != c.Y || d.NormalizedX != c.Nx || d.NormalizedY != c.Ny || d.ScreenWidth != 2560 || d.ScreenHeight != 1440)
        throw new Exception($"Unexpected result for {c.Input}: {JsonSerializer.Serialize(result)}");
}

foreach (string input in new[] { "", "not found", "未找到", "无法定位", "{\"error\":\"not found\"}" })
    if (LocateOutputParser.Parse(input, 2560, 1440).Status != LocateParseStatus.NotFound)
        throw new Exception($"Expected not found: {input}");

foreach (string input in new[] { "{\"x\": 500, \"y\": null}", "coordinates: unknown", "{\"x\":abc,\"y\":123}", "(852,273)" })
    if (LocateOutputParser.Parse(input, 2560, 1440).Status != LocateParseStatus.ParseError)
        throw new Exception($"Expected parse error: {input}");

var secondary = LocateOutputParser.Parse("{\"x\":0.5,\"y\":0.25}", 2560, 1440, -2560, 100).Data!;
if (secondary.X != -1280 || secondary.Y != 460) throw new Exception("Incorrect monitor origin");
Console.WriteLine($"Passed {cases.Length + 10} locate parser checks.");
