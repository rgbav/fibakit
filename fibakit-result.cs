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

// A result is either Ok<T> or Error<TError>. Include this file and match both cases:
//
//   #!/usr/bin/env dotnet
//   #:include fibakit-result.cs
//
//   Result<int, string> result = int.TryParse("42", out var value)
//       ? Ok(value) : Error("Invalid number");
//   Console.WriteLine(result switch
//   {
//       Ok<int> ok => $"Value: {ok.Value}",
//       Error<string> error => $"Error: {error.Value}",
//   });

global using static ResultHelper;

public record struct Ok<T>(T Value);

public record struct Ok();

public record struct Error<T>(T Value);

public union Result<T, TError>(Ok<T>, Error<TError>);

public union Result<TError>(Ok, Error<TError>);

public static class ResultHelper
{
    public static Ok<T> Ok<T>(T value) => new Ok<T>(value);

    public static Ok Ok() => new Ok();

    public static Error<TError> Error<TError>(TError value) => new Error<TError>(value);
}