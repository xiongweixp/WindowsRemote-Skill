namespace Win11RemoteControl.Models;

public class ApiResponse
{
    public int Code { get; set; }
    public string Msg { get; set; } = string.Empty;
    public object? Data { get; set; }

    public static ApiResponse Success(object? data = null, string msg = "success") =>
        new() { Code = 200, Msg = msg, Data = data };

    public static ApiResponse Forbidden(string msg = "invalid or missing auth token") =>
        new() { Code = 403, Msg = msg };

    public static ApiResponse BadRequest(string msg) =>
        new() { Code = 400, Msg = msg };

    public static ApiResponse ServerError(string msg = "internal server error") =>
        new() { Code = 500, Msg = msg };
}
