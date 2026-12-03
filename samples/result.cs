#!/usr/bin/env dotnet
#:include ../fibakit-result.cs

using System.Runtime.ExceptionServices;

// dotnet run samples/result.cs

var msg = ReadFile("example.txt") switch
{
    Ok<string> ok => ok.Value,
    Error<ExceptionDispatchInfo> error => $"Error: {error.Value.SourceException.Message}",
};

Console.WriteLine(msg);

static Result<string, ExceptionDispatchInfo> ReadFile(string path)
{
    try
    {
        var content = System.IO.File.ReadAllText(path);
        return Ok(content);
    }
    catch (Exception ex)
    {
        return Error(ExceptionDispatchInfo.Capture(ex));
    }
}