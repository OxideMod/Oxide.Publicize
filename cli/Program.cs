using System.Reflection;
using System.Reflection.PortableExecutable;

namespace Oxide.Publicize.CLI;

public static class Program
{
    public const int ExitSuccess = 0;
    public const int ExitBadArguments = 1;
    public const int ExitAssemblyFailed = 2;

    private const string Usage = "Usage: Oxide.Publicize.CLI --input <dir> --output <dir> [--ignoredassemblies A,B] [--assemblies A,B]";

    private static int Main(string[] args) => Run(args);

    public static int Run(string[] args)
    {
        if (!TryParseArguments(args, out string? input, out string? output, out HashSet<string> ignored, out HashSet<string>? include, out string? error))
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine(Usage);
            return ExitBadArguments;
        }

        string inputPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(input!));
        string outputPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output!));

        if (!Directory.Exists(inputPath))
        {
            Console.Error.WriteLine($"Input folder does not exist: {inputPath}");
            return ExitBadArguments;
        }

        if (outputPath.Equals(inputPath, StringComparison.OrdinalIgnoreCase) ||
            outputPath.StartsWith(inputPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("The output folder cannot be the input folder or inside it.");
            return ExitBadArguments;
        }

        bool failed = false;
        bool failureReported = false;
        PublicizeOptions options = new()
        {
            SearchDirectories = new[] { inputPath },
            Log = Console.WriteLine,
            OnError = (_, _) => failureReported = true
        };

        Directory.CreateDirectory(outputPath);

        foreach (string dllFile in Directory.EnumerateFiles(inputPath, "*.dll"))
        {
            if (include != null && !include.Contains(Path.GetFileNameWithoutExtension(dllFile)))
            {
                continue;
            }

            string fileName = Path.GetFileName(dllFile);
            if (!IsManagedAssembly(dllFile))
            {
                Console.WriteLine($"Skipped {fileName} (not a .NET assembly)");
                continue;
            }

            try
            {
                failureReported = false;
                byte[] bytes = File.ReadAllBytes(dllFile);
                bool patched = false;
                bool isIgnored = ignored.Any(prefix => fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                byte[] result = isIgnored ? bytes : Publicizer.Run(bytes, options, out patched);
                File.WriteAllBytes(Path.Combine(outputPath, fileName), result);

                if (failureReported)
                {
                    failed = true;
                    Console.Error.WriteLine($"Failed to patch {fileName}, it was copied unchanged");
                }
                else
                {
                    Console.WriteLine(patched ? $"Patched {fileName}" : $"Copied {fileName} (nothing to patch)");
                }
            }
            catch (Exception ex)
            {
                failed = true;
                Console.Error.WriteLine($"Failed to process {fileName}: {ex.Message}");
            }
        }

        return failed ? ExitAssemblyFailed : ExitSuccess;
    }

    private static bool TryParseArguments(string[] args, out string? input, out string? output, out HashSet<string> ignored, out HashSet<string>? include, out string? error)
    {
        input = null;
        output = null;
        ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        include = null;
        error = null;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal))
            {
                error = $"Unexpected argument: {arg}";
                return false;
            }

            string[] split = arg.Split('=', 2);
            string key = split[0].Substring(2).ToLowerInvariant();
            string? value = split.Length > 1 ? split[1] : null;

            if (key != "input" && key != "output" && key != "ignoredassemblies" && key != "assemblies")
            {
                error = $"Unknown option: {split[0]}";
                return false;
            }

            if (value == null && i + 1 < args.Length)
            {
                value = args[++i];
            }

            if (string.IsNullOrWhiteSpace(value))
            {
                error = $"Option --{key} needs a value.";
                return false;
            }

            if (key == "input")
            {
                input = value;
            }
            else if (key == "output")
            {
                output = value;
            }
            else if (key == "ignoredassemblies")
            {
                ignored = ParseList(value);
            }
            else
            {
                include = ParseList(value);
            }
        }

        if (input == null || output == null)
        {
            error = "Both --input and --output are required.";
            return false;
        }

        return true;
    }

    private static bool IsManagedAssembly(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            using PEReader reader = new(stream);
            return reader.HasMetadata;
        }
        catch (BadImageFormatException)
        {
            return false;
        }
    }

    private static HashSet<string> ParseList(string value)
    {
        string[] names = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }
}
