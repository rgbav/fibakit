#!/usr/bin/env dotnet
#:include ../fibakit-arg-parser.cs

// From the repository root: dotnet run samples/arguments.cs -- -p file.txt --mode fast -t red,blue -c 2 -v
var options = ParseArgs(cli => (
    // Required: -p file.txt
    path: cli.Get<string>('p'),
    // Optional: --mode fast
    mode: cli.Get<string?>(["mode", 'm'], AllowedValues("fast", "safe")),
    // List: -t red,blue -t green
    tags: cli.Get<string[]>(["tag", 't'], Default(new[] { "all" })),
    // Defaults to 1
    count: cli.Get<int>(["count", 'c'], Default(1)),
    // False unless -v is supplied
    verbose: cli.GetFlag(["verbose", 'v']),
    // Optional JSON: --host '{"name":"server"}'
    host: cli.GetJson<HostConfig?>("host")
));

Console.WriteLine(options);

record HostConfig(string Name);