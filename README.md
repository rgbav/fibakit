# fibakit

fibakit (File-based app kit) is a collection of C# files you can copy into your
own repository to build simple file-based apps and scripts. No package or
project file is needed.

## Argument parser

[`fibakit-arg-parser.cs`](fibakit-arg-parser.cs) parses command-line options
into the values your script needs. It currently requires the .NET 11 SDK.
It is intended for simple scripts, such as DevOps automation, rather than as
a fully fledged argument parser for complex command-line applications.

Copy the file alongside your script, then include it:

```csharp
#!/usr/bin/env dotnet
#:include fibakit-arg-parser.cs

var options = ParseArgs(cli => (
    path: cli.Get<string>(["path", 'p']),
    verbose: cli.GetFlag(["verbose", 'v'])
));

Console.WriteLine(options);
```

Save this as `app.cs` and run it:

```sh
dotnet run app.cs -- -p file.txt -v
```

The `--` separates `dotnet run` options from your app's arguments. The parser
also supports optional values, defaults, allowed values, arrays, and JSON. See
the [sample](samples/arguments.cs) for more.

## Result

[`fibakit-result.cs`](fibakit-result.cs) provides `Result<T, TError>` for
returning either `Ok(value)` or `Error(value)`. Copy it alongside your script
and include it with `#:include fibakit-result.cs`. It requires the .NET 11 SDK.

```csharp
#!/usr/bin/env dotnet
#:include fibakit-result.cs

Result<int, string> result = int.TryParse("42", out var value)
    ? Ok(value) 
    : Error("Invalid number");

Console.WriteLine(result switch
{
    Ok<int> ok => $"Value: {ok.Value}",
    Error<string> error => $"Error: {error.Value}",
});
```

## Logging

[`fibakit-logging.cs`](fibakit-logging.cs) provides `LogInfo`, `LogWarn`, and
`LogError` for timestamped console messages. Copy and include it like the other
files; info and warnings go to stdout, and errors go to stderr. See the
[sample](samples/logging.cs) for usage.


## License

[MIT License](LICENSE).