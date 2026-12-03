#!/usr/bin/env dotnet
#:property TargetFramework=net11.0

using System.Diagnostics;
using System.Runtime.CompilerServices;

var app = Path.GetFullPath(Path.Combine(TestDirectory(), "..", "samples", "arguments.cs"));
var failures = 0;

await Check("defaults", 0,
    "path=file.txt;\nmode=(none);\ntags=all;\ncount=1;\nverbose=False;\nhost=(none)\")",
    "-p", "file.txt");
await Check("aliases and values", 0,
    "path=file.txt;\nmode=fast;\ntags=red,blue,green;\ncount=-4;\nverbose=True;\nhost=server\")",
    "-p", "file.txt", "-m", "fast", "-t", "red,blue", "-t", "green", "-c", "-4", "-v", "--host", """{"name":"server"}""");
await Check("equals syntax and false flag", 0,
    "path=-file;\nmode=safe;\ntags=all;\ncount=2;\nverbose=False;\nhost=(none)\")",
    "-p=-file", "--mode=safe", "--count=2", "--verbose=false");
await Check("missing required option", 2,
    "error: missing required option -p.");
await Check("missing value", 2,
    "error: -p expects a value.",
    "-p");
await Check("unknown option", 2,
    "error: unknown option --unknown.",
    "-p", "file.txt", "--unknown", "value");
await Check("invalid allowed value", 2,
    "error: --mode doesn't accept 'slow'. Allowed: fast, safe.",
    "-p", "file.txt", "--mode", "slow");
await Check("invalid number", 2,
    "error: --count expects Int32, got 'many'.",
    "-p", "file.txt", "--count", "many");
await Check("repeated scalar", 2,
    "error: --mode was given more than once (--mode, -m).",
    "-p", "file.txt", "--mode", "fast", "-m", "safe");

if (failures > 0)
{
    Console.Error.WriteLine($"{failures} test(s) failed.");
    return 1;
}

Console.WriteLine("All tests passed.");
return 0;

async Task Check(string name, int expectedStatus, string expectedOutput, params string[] args)
{
    var start = new ProcessStartInfo("dotnet")
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    start.ArgumentList.Add("run");
    start.ArgumentList.Add(app);
    start.ArgumentList.Add("--");
    foreach (var arg in args)
    {
        start.ArgumentList.Add(arg);
    }

    using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start dotnet.");
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    var output = (await stdout).Replace("\r\n", "\n").TrimEnd('\n');
    var error = (await stderr).Replace("\r\n", "\n").TrimEnd('\n');
    var expectedStdout = expectedStatus == 0 ? expectedOutput : "";
    var expectedStderr = expectedStatus == 0 ? "" : expectedOutput;
    if (process.ExitCode == expectedStatus && output == expectedStdout && error == expectedStderr)
    {
        Console.WriteLine($"PASS: {name}");
    }
    else
    {
        failures++;
        Console.Error.WriteLine($"FAIL: {name} (exit {process.ExitCode}, expected {expectedStatus})");
        Console.Error.WriteLine($"Expected stdout: {expectedStdout}\nActual stdout: {output}");
        Console.Error.WriteLine($"Expected stderr: {expectedStderr}\nActual stderr: {error}");
    }
}

static string TestDirectory([CallerFilePath] string file = "") =>
    Path.GetDirectoryName(file) ?? throw new InvalidOperationException("Cannot locate the test app.");
