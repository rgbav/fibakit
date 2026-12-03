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
    verbose: cli.GetFlag(["verbose", 'v'])));

Console.WriteLine(options);
```

Save this as `app.cs` and run it:

```sh
dotnet run app.cs -- -p file.txt -v
```

The `--` separates `dotnet run` options from your app's arguments. The parser
also supports optional values, defaults, allowed values, arrays, and JSON. See
the [sample](samples/arguments.cs) for more.

## Tests

Run the basic argument parser tests with the .NET 11 SDK:

```sh
dotnet run tests/test-args.cs
```

## License

[MIT License](LICENSE).