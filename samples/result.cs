#!/usr/bin/env dotnet
#:include ../fibakit-result.cs

using System.Runtime.ExceptionServices;
using System.Net.NetworkInformation;

// dotnet run samples/result.cs

var msg = ReadFile("example.txt") switch
{
    Ok<string> ok => ok.Value,
    Error<ExceptionDispatchInfo> error => $"Error: {error.Value.SourceException.Message}",
};

Console.WriteLine(msg);

Console.WriteLine(Ping("localhost") switch
{
    Ok => "Ping successful",
    Error<string> error => $"Error: {error.Value}",
});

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

static Result<string> Ping(string host)
{
    var ping = new Ping();
    var reply = ping.Send(host);

    return reply.Status == IPStatus.Success 
        ? Ok() 
        : Error($"Ping failed: {reply.Status}");
}