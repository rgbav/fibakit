#:property TargetFramework=net11.0

/*
MIT License

Copyright (c) 2026 fibakit contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
*/

// Include this file for timestamped console logging:
//
//   #!/usr/bin/env dotnet
//   #:include fibakit-logging.cs
//
//   LogInfo("Starting");
//   LogWarn("Retrying");
//   LogError("Failed");
//
// Info and warnings go to stdout; errors go to stderr. Timestamps are UTC.

global using static FibakitLogging;

using System.Globalization;

public static class FibakitLogging
{
    public static void LogInfo(string message) => Write(Console.Out, "INFO", message);

    public static void LogWarn(string message) => Write(Console.Out, "WARN", message);

    public static void LogError(string message) => Write(Console.Error, "ERROR", message);

    private static void Write(TextWriter output, string level, string message)
    {
        var timestamp = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        output.WriteLine($"{timestamp} [{level}] {message}");
    }
}
