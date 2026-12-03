#:property Nullable=enable
#:property TargetFramework=net11.0
#:property PublishAot=false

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

// arg-parser.cs: a single-file command-line parser for .NET file-based apps.
//
// Include it with `#:include filakit-arg-parser.cs`, then shape the result as a tuple in one lambda.
// Required/optional comes from nullability (string vs string?), like PowerShell's [Parameter(Mandatory)].
// Mistakes print a one-line error and exit: code 2 for the user, code 1 for setup errors in your code.
//
//   #!/usr/bin/env dotnet
//   #:include filakit-arg-parser.cs
//
//   var (path, mode, tags, count, verbose, host) = ParseArgs(cli => (
//       cli.Get<string>(["path", 'p']),                                 // required:     --path a | -p a | --path=a
//       cli.Get<string?>(["mode", 'm'], AllowedValues("fast", "safe")), // optional, only fast or safe
//       cli.Get<string[]>(["tag", 't'], Default(new[] { "all" })),      // list: -t a b | -t a,b | -t a -t b
//       cli.Get<int>(["count", 'c'], Default(1)),                       // default when omitted
//       cli.GetFlag(["verbose", 'v']),                                  // switch: -v | --verbose=false
//       cli.GetJson<HostConfig?>(["host"])));                           // JSON: --host '{"ip":"1.2.3.4","port":80}'
//
//   record HostConfig(string Ip, int Port);
//
// Names: a string is a long option (--path), a char a short one (-p). Pass one name ("path") or a list (["path", 'p']).
// Rules combine freely: Default(...) and AllowedValues(...) can be used together, in any order.
// Values starting with "-" followed by a letter are options; use --name=value for such values (-4 is a value).
// With `dotnet run`, put `--` before the app's arguments: dotnet run app.cs -- -p a -v

global using static ArgParser;

using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Restricts an option to a fixed set of values, like PowerShell's <c>[ValidateSet()]</c>.
/// </summary>
public sealed record AllowedValues(object[] Values);

/// <summary>
/// The value an option takes when it is omitted, like <c>$x = value</c> in PowerShell.
/// </summary>
public sealed record DefaultValue<T>(T Value);

/// <summary>
/// A rule for an option. <see cref="DefaultValue{T}"/> is typed, so <c>Default("x")</c> on an int option doesn't compile.
/// </summary>
public union ArgRule<T>(AllowedValues, DefaultValue<T>);

/// <summary>
/// An option name: a string is a long name (<c>--output</c>), a char a short one (<c>-o</c>).
/// </summary>
public union ArgName(string, char)
{
    public override string ToString() => this switch
    {
        string s => "--" + s,
        char c => "-" + c,
    };
}

/// <summary>
/// The user typed something wrong; reported as <c>error: ...</c> with exit code 2.
/// </summary>
internal sealed record UsageError(string Message);

/// <summary>
/// The app uses ArgParser wrong; reported as <c>ArgParser setup error: ...</c> with exit code 1.
/// </summary>
internal sealed record SetupError(string Message);

internal union ArgError(UsageError, SetupError)
{
    public string Message => this switch
    {
        UsageError e => e.Message,
        SetupError e => e.Message,
    };
}

internal sealed class ArgException(ArgError error) : Exception(error.Message)
{
    public ArgError Error { get; } = error;
}

/// <summary>
/// One Get/GetFlag/GetJson call, recorded so presence can be checked after the lambda ran.
/// </summary>
internal sealed record Call(string Name, Type Type, bool Present, bool HasDefault);

/// <summary>
/// Parses the command line into a tuple you shape in a lambda. Rules combine like PowerShell parameter attributes:
/// <list type="bullet">
/// <item><c>Get&lt;string&gt;</c> is required, <c>Get&lt;string?&gt;</c> optional (<c>[Parameter(Mandatory)]</c>).</item>
/// <item><see cref="Default{T}"/> sets the value used when the option is omitted.</item>
/// <item><see cref="AllowedValues{T}"/> restricts the accepted values (<c>[ValidateSet()]</c>).</item>
/// <item>Extra names are aliases (<c>[Alias()]</c>): <c>["output", 'o']</c> accepts <c>--output</c> and <c>-o</c>.</item>
/// </list>
/// </summary>
/// <example>
/// <code>
/// var (path, verbose) = ParseArgs(cli => (
///     cli.Get&lt;string&gt;(["path", 'p']),
///     cli.GetFlag(["verbose", 'v'])));
/// </code>
/// </example>
public static class ArgParser
{
    // At runtime C# can't tell Get<string> from Get<string?> in a lambda without a declared return type.
    // ParseArgs therefore receives the lambda's source text (via [CallerArgumentExpression]) and reads
    // the written type arguments from it; see Written().

    /// <summary>
    /// Finds <c>.Get</c>, <c>.GetFlag</c> and <c>.GetJson</c> calls in source order.
    /// Group 1 is the method, group 2 the <c>&lt;</c> that starts the type argument.
    /// </summary>
    private static readonly Regex ReaderCall = new(@"\.\s*(GetJson|GetFlag|Get)\s*(<)?", RegexOptions.Compiled);

    /// <summary>
    /// Matches comments and string/char literals. They are blanked before scanning, so a commented-out
    /// <c>// cli.Get&lt;string?&gt;(...)</c> or text like <c>"use .Get&lt;int&gt;"</c> isn't counted as a call.
    /// </summary>
    private static readonly Regex CommentsAndStrings = new(
        @"//[^\n]*|/\*.*?\*/|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'",
        RegexOptions.Compiled | RegexOptions.Singleline);

    /// <summary>Accepts only the given values. Every element of an array option is checked.</summary>
    public static AllowedValues AllowedValues<T>(params T[] values) where T : notnull => new([.. values.Cast<object>()]);

    /// <summary>Uses <paramref name="value"/> when the option is omitted, so the option is never missing.</summary>
    public static DefaultValue<T> Default<T>(T value) => new(value);

    /// <summary>
    /// Reads the command line with <paramref name="select"/> and returns its result.
    /// On a mistake it prints a one-line error and exits: code 2 for user errors, 1 for setup errors.
    /// </summary>
    /// <param name="select">Returns one Get/GetFlag/GetJson call per tuple element, in order.</param>
    /// <param name="source">Filled in by the compiler; lets ArgParser see <c>Get&lt;string?&gt;</c> at runtime.</param>
    public static T ParseArgs<T>(Func<Cli, T> select, [CallerArgumentExpression(nameof(select))] string source = "")
    {
        try
        {
            var cli = new Cli(Environment.GetCommandLineArgs()[1..]);
            var result = select(cli);
            cli.Validate(Optionality(select, source, cli.Calls));
            return result;
        }
        catch (ArgException e)
        {
            var (code, prefix) = e.Error switch
            {
                UsageError => (2, "error"),
                SetupError => (1, "ArgParser setup error"),
            };
            Console.Error.WriteLine($"{prefix}: {e.Message}");
            Environment.Exit(code);
            throw;
        }
    }

    internal static ArgException Usage(string message) => new(new UsageError(message));

    internal static ArgException Setup(string message) => new(new SetupError(message));

    /// <summary>
    /// Per call: true = optional (<c>T?</c>), false = required (<c>T</c>), null = unknown.
    /// A declared lambda return type is read via reflection; otherwise the written <c>Get&lt;T?&gt;</c> decides.
    /// </summary>
    private static bool?[] Optionality(Delegate select, string source, List<Call> calls)
    {
        var declared = Elements(new NullabilityInfoContext().Create(select.Method.ReturnParameter)).ToList();
        if (declared.Count != calls.Count)
        {
            throw Setup(
                $"the lambda returns {declared.Count} value(s) but makes {calls.Count} Get/GetFlag/GetJson call(s). " +
                "Return one call per tuple element.");
        }

        var written = Written(source) is { } w && w.Count == calls.Count ? w : null;
        return [.. declared.Select((element, i) =>
            element.Type != calls[i].Type
                ? throw Setup(
                    $"tuple element {i + 1} is {element.Type.Name}, but call {i + 1} ({calls[i].Name}) " +
                    $"returns {calls[i].Type.Name}. Keep the calls in tuple order.")
                : element.ReadState switch
                {
                    NullabilityState.Nullable => true,
                    NullabilityState.NotNull => false,
                    _ => written?[i],
                })];
    }

    /// <summary>Flattens a value tuple, including the nested TRest of tuples with more than 7 elements.</summary>
    private static IEnumerable<NullabilityInfo> Elements(NullabilityInfo info) =>
        info.Type.FullName?.StartsWith("System.ValueTuple`", StringComparison.Ordinal) == true
            ? info.GenericTypeArguments.SelectMany((arg, i) => i == 7 ? Elements(arg) : [arg])
            : [info];

    /// <summary>
    /// Reads the lambda's source text and returns one entry per reader call in source order:
    /// <c>Get&lt;X?&gt;</c> is true (optional), <c>Get&lt;X&gt;</c> false (required), GetFlag null (never needed).
    /// The n-th entry belongs to the n-th tuple element. Returns null when the calls can't be read,
    /// e.g. when they live in a helper method; ParseArgs then asks for a declared return type instead.
    /// </summary>
    private static List<bool?>? Written(string source)
    {
        // Drop comments and turn string/char literals into "" so only real code is scanned.
        source = CommentsAndStrings.Replace(source, m => m.Value[0] == '/' ? "" : "\"\"");

        List<bool?> result = [];
        foreach (Match call in ReaderCall.Matches(source))
        {
            if (call.Groups[1].Value == "GetFlag")
            {
                result.Add(null);
                continue;
            }

            // Get/GetJson always need an explicit <T>; without it the call can't be read.
            if (!call.Groups[2].Success)
            {
                return null;
            }

            // Walk to the matching '>' so nested generics like Dictionary<string, int>? work.
            int start = call.Index + call.Length, end = start, depth = 1;
            while (depth > 0 && end < source.Length)
            {
                depth += source[end++] switch { '<' => 1, '>' => -1, _ => 0 };
            }

            if (depth > 0)
            {
                return null;
            }

            result.Add(source[start..(end - 1)].TrimEnd().EndsWith('?'));
        }

        return result;
    }
}

/// <summary>
/// The command line as seen inside the <see cref="ArgParser.ParseArgs{T}"/> lambda.
/// </summary>
public sealed class Cli
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly List<(string Name, List<string> Values)> given = [];
    private readonly HashSet<string> used = [];

    internal Cli(string[] args)
    {
        foreach (var arg in args)
        {
            // -o is a short name only when a letter follows, so -4 stays a value.
            var name = arg.StartsWith("--", StringComparison.Ordinal) ? arg.Split('=', 2)[0]
                : arg.Length > 1 && arg[0] == '-' && char.IsLetter(arg[1]) ? arg[..2]
                : null;

            if (name is null)
            {
                if (given.Count == 0)
                {
                    throw Usage($"unexpected value '{arg}'. Values must follow an option.");
                }

                given[^1].Values.Add(arg);
                continue;
            }

            var rest = arg[name.Length..];
            if (name == "--" || rest.Length > 0 && rest[0] != '=')
            {
                throw Usage($"expected --name, -n, followed by a value or =value, got '{arg}'.");
            }

            given.Add((name, rest.Length > 0 ? [rest[1..]] : []));
        }
    }

    internal List<Call> Calls { get; } = [];

    /// <inheritdoc cref="Get{T}(IReadOnlyList{ArgName}, ReadOnlySpan{ArgRule{T}})"/>
    /// <param name="name">The option name, e.g. <c>"output"</c> or <c>'o'</c>.</param>
    public T Get<T>(ArgName name, params ReadOnlySpan<ArgRule<T>> rules) => Get([name], rules);

    /// <summary>
    /// Reads one value (<c>--x a</c>, <c>--x=a</c>), converted to <typeparamref name="T"/>.
    /// An array <typeparamref name="T"/> collects every value: <c>--x a b</c>, <c>--x a,b</c> and <c>--x a --x b</c>.
    /// </summary>
    /// <param name="names">The option name and its aliases, e.g. <c>["output", 'o']</c>.</param>
    /// <param name="rules"><see cref="ArgParser.Default{T}"/> and/or <see cref="ArgParser.AllowedValues{T}"/>.</param>
    public T Get<T>(IReadOnlyList<ArgName> names, params ReadOnlySpan<ArgRule<T>> rules)
    {
        var (fallback, allowed) = Resolve(names, rules);
        var type = typeof(T).IsArray ? typeof(T).GetElementType()! : typeof(T);
        if (!IsConvertible(type))
        {
            throw Setup($"{names[0]}: {type.Name} can't be parsed from text. Use GetJson<{typeof(T).Name}> instead.");
        }

        if (!typeof(T).IsArray)
        {
            var hit = One(names, "Use an array type like Get<string[]> for lists.");
            return Finish(names, fallback, allowed, hit is { } h ? (h.Name, Parse(type, h.Name, h.Value)) : null);
        }

        var items = Find(names)
            .SelectMany(h => h.Values.Count == 0
                ? throw Usage($"{h.Name} expects at least one value.")
                : h.Values
                    .SelectMany(v => v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    .Select(v => Parse(type, h.Name, v)))
            .ToArray();

        var array = Array.CreateInstance(type, items.Length);
        Array.Copy(items, array, items.Length);
        return Finish(names, fallback, allowed, items.Length == 0 ? null : (names[0].ToString(), array));
    }

    /// <inheritdoc cref="GetJson{T}(IReadOnlyList{ArgName}, ReadOnlySpan{ArgRule{T}})"/>
    /// <param name="name">The option name, e.g. <c>"config"</c> or <c>'c'</c>.</param>
    public T GetJson<T>(ArgName name, params ReadOnlySpan<ArgRule<T>> rules) => GetJson([name], rules);

    /// <summary>
    /// Reads one value as a JSON document, e.g. <c>--config '{"port":80}'</c>. Extra JSON properties are ignored;
    /// missing ones are an error. A JSON <c>null</c> counts as omitted.
    /// </summary>
    /// <param name="names">The option name and its aliases, e.g. <c>["config", 'c']</c>.</param>
    /// <param name="rules"><see cref="ArgParser.Default{T}"/> and/or <see cref="ArgParser.AllowedValues{T}"/>.</param>
    public T GetJson<T>(IReadOnlyList<ArgName> names, params ReadOnlySpan<ArgRule<T>> rules)
    {
        var (fallback, allowed) = Resolve(names, rules);
        var hit = One(names, "Quote the JSON so it is one argument.");

        object? value = null;
        if (hit is { } h)
        {
            try
            {
                value = JsonSerializer.Deserialize<T>(h.Value, Json);
            }
            catch (JsonException e)
            {
                throw Usage($"{h.Name} is not valid JSON for {typeof(T).Name}: {e.Message}");
            }
        }

        return Finish(names, fallback, allowed, value is null ? null : (hit!.Value.Name, value));
    }

    /// <inheritdoc cref="GetFlag(IReadOnlyList{ArgName})"/>
    /// <param name="name">The flag name, e.g. <c>"verbose"</c> or <c>'v'</c>.</param>
    public bool GetFlag(ArgName name) => GetFlag([name]);

    /// <summary>
    /// Reads a switch: <c>--x</c> is true, <c>--x=false</c> is false, omitted is false.
    /// </summary>
    /// <param name="names">The flag name and its aliases, e.g. <c>["verbose", 'v']</c>.</param>
    public bool GetFlag(IReadOnlyList<ArgName> names)
    {
        var hits = Find(names);
        Calls.Add(new(names[0].ToString(), typeof(bool), hits.Count > 0, HasDefault: true));
        return hits switch
        {
            [] => false,
            [{ Values: [] }] => true,
            [{ Values: [var value] } hit] => (bool)Parse(typeof(bool), hit.Name, value),
            [var hit] => throw Usage($"{hit.Name} is a flag and takes no value list."),
            _ => throw Repeated(names, hits),
        };
    }

    /// <summary>
    /// Runs after the lambda: rejects undetermined presence, missing required options and unknown options.
    /// </summary>
    internal void Validate(bool?[] optional)
    {
        var unknown = Calls
            .Where((call, i) => !call.HasDefault && optional[i] is null)
            .Select(call => call.Name)
            .ToList();
        if (unknown.Count > 0)
        {
            throw Setup($"""
                can't tell whether {string.Join(", ", unknown)} may be omitted.
                Write the Get<...> calls directly in the ParseArgs lambda, or declare its return type:

                    ParseArgs((string path, string? output) (cli) => (...))
                """);
        }

        var missing = Calls.Where((call, i) => !call.Present && !call.HasDefault && optional[i] == false).FirstOrDefault();
        if (missing is not null)
        {
            throw Usage($"missing required option {missing.Name}.");
        }

        if (given.FirstOrDefault(g => !used.Contains(g.Name)) is { Name: { } name })
        {
            throw Usage($"unknown option {name}.");
        }
    }

    /// <summary>
    /// Splits the rules and checks them against each other and against <typeparamref name="T"/>.
    /// </summary>
    private static (DefaultValue<T>? Default, AllowedValues? Allowed) Resolve<T>(
        IReadOnlyList<ArgName> names, ReadOnlySpan<ArgRule<T>> rules)
    {
        if (names.Count == 0)
        {
            throw Setup("every option needs at least one name.");
        }

        DefaultValue<T>? fallback = null;
        AllowedValues? allowed = null;
        foreach (var rule in rules)
        {
            switch (rule)
            {
                case DefaultValue<T> value when fallback is null:
                    fallback = value;
                    break;
                case AllowedValues values when allowed is null:
                    allowed = values;
                    break;
                case null:
                    throw Setup($"{names[0]}: pass Default(...) or AllowedValues(...), not default.");
                default:
                    throw Setup($"{names[0]}: Default(...) and AllowedValues(...) may each be given only once.");
            }
        }

        var type = typeof(T).IsArray ? typeof(T).GetElementType()! : typeof(T);
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (allowed?.Values.FirstOrDefault(v => v.GetType() != type) is { } wrong)
        {
            throw Setup(
                $"{names[0]}: AllowedValues value '{wrong}' is a {wrong.GetType().Name}, but the option holds {type.Name}.");
        }

        if (allowed is not null
            && fallback is { Value: { } d }
            && Items(d).FirstOrDefault(v => !allowed.Values.Contains(v)) is { } outside)
        {
            throw Setup(
                $"{names[0]}: the default '{outside}' is not in AllowedValues({string.Join(", ", allowed.Values)}).");
        }

        return (fallback, allowed);
    }

    /// <summary>
    /// Records the call, applies the default when nothing was found, and checks allowed values.
    /// </summary>
    private T Finish<T>(
        IReadOnlyList<ArgName> names, DefaultValue<T>? fallback, AllowedValues? allowed, (string Name, object Value)? found)
    {
        Calls.Add(new(names[0].ToString(), typeof(T), found is not null, fallback is not null));
        if (found is not { } f)
        {
            return fallback is null ? default! : fallback.Value;
        }

        if (allowed is not null && Items(f.Value).FirstOrDefault(v => !allowed.Values.Contains(v)) is { } invalid)
        {
            throw Usage($"{f.Name} doesn't accept '{invalid}'. Allowed: {string.Join(", ", allowed.Values)}.");
        }

        return (T)f.Value;
    }

    /// <summary>
    /// Returns every occurrence of the option under any of its names, in command-line order.
    /// </summary>
    private List<(string Name, List<string> Values)> Find(IReadOnlyList<ArgName> names)
    {
        if (names.Count == 0)
        {
            throw Setup("every option needs at least one name.");
        }

        var bad = names.FirstOrDefault(n => n switch
        {
            string s => s.Length == 0 || s.StartsWith('-'),
            char c => !char.IsLetter(c),
        });
        if (bad is { Value: not null })
        {
            throw Setup(
                $"'{bad.Value}' is not a valid option name. Use a word like \"output\" for --output or a letter like 'o' for -o.");
        }

        var keys = names.Select(n => n.ToString()).ToHashSet();
        var hits = given.Where(g => keys.Contains(g.Name)).ToList();
        used.UnionWith(hits.Select(h => h.Name));
        return hits;
    }

    /// <summary>
    /// Returns the single value of the option, or null when it is omitted.
    /// </summary>
    private (string Name, string Value)? One(IReadOnlyList<ArgName> names, string hint) => Find(names) switch
    {
        [] => null,
        [{ Values: [var value] } hit] => (hit.Name, value),
        [{ Values: [] } hit] => throw Usage($"{hit.Name} expects a value."),
        [var hit] => throw Usage($"{hit.Name} expects one value, got {hit.Values.Count}. {hint}"),
        var hits => throw Repeated(names, hits),
    };

    private static ArgException Repeated(IReadOnlyList<ArgName> names, List<(string Name, List<string> Values)> hits) =>
        Usage($"{names[0]} was given more than once ({string.Join(", ", hits.Select(h => h.Name))}).");

    private static IEnumerable<object> Items(object value) => value is Array array ? array.Cast<object>() : [value];

    private static bool IsConvertible(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsEnum || typeof(IConvertible).IsAssignableFrom(type);
    }

    private static object Parse(Type type, string name, string text)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        try
        {
            return type.IsEnum
                ? Enum.Parse(type, text, ignoreCase: true)
                : Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException or InvalidCastException or ArgumentException)
        {
            throw Usage($"{name} expects {type.Name}, got '{text}'.");
        }
    }
}
