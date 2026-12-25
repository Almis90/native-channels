using System.Reflection;
using System.Text.RegularExpressions;
using ContractSample;

var check = args is ["--check"];
if (args.Length != 0 && !check)
{
    throw new ArgumentException("Run from the sample directory with no arguments or --check.");
}
if (!File.Exists("Contract.cs"))
{
    throw new InvalidOperationException("Run from samples/ContractGeneration.");
}

var methods = ReadContract();
var files = new Dictionary<string, string>
{
    ["CurrencyClient.g.cs"] = Client(methods),
    ["CurrencyHost.kt"] = Kotlin(methods),
    ["CurrencyHost.swift"] = Swift(methods),
};
foreach (var (file, source) in files)
{
    var path = Path.Combine("obj", "bindings", file);
    var content = source.ReplaceLineEndings("\n") + "\n";
    if (check)
    {
        if (!File.Exists(path) || File.ReadAllText(path) != content)
        {
            Console.Error.WriteLine($"Missing or stale binding: {path}");
            Environment.ExitCode = 1;
        }
    }
    else
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}

static Operation[] ReadContract()
{
    var type = typeof(ICurrencyApi);
    var channel = ICurrencyApi.Channel;
    if (!Regex.IsMatch(channel, @"\A[a-z][a-z0-9_.]{0,255}\z") || type.GetInterfaces().Length != 0)
    {
        throw new InvalidOperationException("Expected a simple interface with a lowercase ASCII channel name.");
    }

    var methods = new List<Operation>();
    var nullability = new NullabilityInfoContext();
    foreach (var method in type.GetMethods().OrderBy(m => m.Name, StringComparer.Ordinal))
    {
        var parameters = method.GetParameters();
        if (
            method.IsStatic
            || !method.IsAbstract
            || method.IsGenericMethod
            || !Regex.IsMatch(method.Name, @"\A[A-Z][a-zA-Z0-9]{0,254}Async\z")
            || method.ReturnType != typeof(Task<string>)
            || parameters.Length != 2
            || parameters[0].ParameterType != typeof(string)
            || parameters[1].ParameterType != typeof(CancellationToken)
            || nullability.Create(parameters[0]).ReadState != NullabilityState.NotNull
            || nullability.Create(method.ReturnParameter).GenericTypeArguments[0].ReadState != NullabilityState.NotNull
        )
        {
            throw new NotSupportedException($"Unsupported currency contract member: {method}");
        }

        var stem = method.Name[..^"Async".Length];
        var wire = char.ToLowerInvariant(stem[0]) + stem[1..];
        methods.Add(new(method.Name, wire, "on" + stem));
    }
    if (methods.Count == 0)
    {
        throw new InvalidOperationException("Expected at least one operation.");
    }
    return methods.ToArray();
}

static string Client(Operation[] methods)
{
    var members = methods.Select(m =>
        $$"""
                public async Task<string> {{m.Managed}}(string input, CancellationToken cancellationToken = default)
                {
                    var result = await channel.InvokeAsync<string>("{{m.Wire}}", input, cancellationToken).ConfigureAwait(false);
                    return result ?? throw new ChannelSerializationException("Expected a string result.");
                }
            """
    );
    return $$"""
        // Generated from Contract.cs
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using NativeChannels;

        namespace ContractSample;

        public sealed class CurrencyClient(IChannelService service) : ICurrencyApi, IDisposable
        {
            private readonly MethodChannel channel = service.GetMethodChannel(ICurrencyApi.Channel);

        {{string.Join("\n\n", members)}}

            public void Dispose() => channel.Dispose();
        }
        """;
}

static string Kotlin(Operation[] methods)
{
    var declarations = methods.Select(m => $"    fun {m.Native}(input: String): String");
    var cases = methods.Select(m => $"            \"{m.Wire}\" -> result.success({m.Native}(argument()))");
    return $$"""
        // Generated from Contract.cs
        package dev.nativechannels.contractsample

        import dev.nativechannels.ChannelError
        import dev.nativechannels.MethodChannel
        import dev.nativechannels.NativeBridge

        interface CurrencyHost {
        {{string.Join("\n", declarations)}}
        }

        fun CurrencyHost.install(bridge: NativeBridge) {
            MethodChannel("{{ICurrencyApi.Channel}}", bridge).setHandler { call, result ->
                fun argument(): String =
                    call.arguments as? String ?: throw ChannelError("invalid_arguments", "Expected a string")
                when (call.method) {
        {{string.Join("\n", cases)}}
                    else -> result.notImplemented()
                }
            }
        }
        """;
}

static string Swift(Operation[] methods)
{
    var declarations = methods.Select(m => $"    func {m.Native}(_ input: String) throws -> String");
    var cases = methods.Select(m => $"            case \"{m.Wire}\": return try self.{m.Native}(argument())");
    return $$"""
        // Generated from Contract.cs
        import NativeChannelsNative

        protocol CurrencyHost {
        {{string.Join("\n", declarations)}}
        }

        extension CurrencyHost {
            func install(_ bridge: NativeBridge) -> Bool {
                MethodChannel("{{ICurrencyApi.Channel}}", bridge: bridge).setAsyncHandler { call in
                    func argument() throws -> String {
                        guard let value = call.arguments as? String else {
                            throw ChannelError("invalid_arguments", "Expected a string")
                        }
                        return value
                    }
                    switch call.method {
        {{string.Join("\n", cases)}}
                    default: throw ChannelError.notImplemented
                    }
                }
            }
        }
        """;
}

internal sealed record Operation(string Managed, string Wire, string Native);
