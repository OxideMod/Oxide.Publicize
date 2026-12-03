extern alias References;
using System;
using System.IO;
using References::Mono.Cecil;

namespace Oxide.Publicize;

public static class Publicizer
{
    public static byte[] Run(byte[] assembly, PublicizeOptions options, out bool patched)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        patched = false;
        string name = "<unknown>";

        try
        {
            using MemoryStream input = new MemoryStream(assembly);
            using DefaultAssemblyResolver resolver = new DefaultAssemblyResolver();
            foreach (string directory in options.SearchDirectories)
            {
                resolver.AddSearchDirectory(directory);
            }

            using AssemblyDefinition definition = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { AssemblyResolver = resolver });
            name = definition.Name?.Name ?? definition.FullName;

            int changes = 0;
            foreach (TypeDefinition type in definition.MainModule.GetTypes())
            {
                changes += Publicize(type);
            }

            options.Log?.Invoke($"Made {changes} members of {name} public");
            if (changes == 0)
            {
                return assembly;
            }

            using MemoryStream output = new MemoryStream();
            definition.Write(output);
            patched = true;
            return output.ToArray();
        }
        catch (Exception exception)
        {
            options.Log?.Invoke($"Failed to publicize {name}: {exception}");
            options.OnError?.Invoke(name, exception);
            patched = false;
            return assembly;
        }
    }

    private static int Publicize(TypeDefinition type)
    {
        int changes = 0;

        if (!IsExcluded(type))
        {
            if (type.IsNested && !type.IsNestedPublic)
            {
                type.IsNestedPublic = true;
                changes++;
            }
            else if (!type.IsNested && !type.IsPublic)
            {
                type.IsPublic = true;
                changes++;
            }
        }

        // Properties go first: their accessors are made public even though the compiler marks those as generated
        foreach (PropertyDefinition property in type.Properties)
        {
            if (IsExcluded(property))
            {
                continue;
            }

            bool getter = MakePublic(property.GetMethod);
            bool setter = MakePublic(property.SetMethod);
            if (getter || setter)
            {
                changes++;
            }
        }

        foreach (FieldDefinition field in type.Fields)
        {
            if (!field.IsPublic && !IsExcluded(field))
            {
                field.IsPublic = true;
                changes++;
            }
        }

        foreach (MethodDefinition method in type.Methods)
        {
            if (!IsExcluded(method) && MakePublic(method))
            {
                changes++;
            }
        }

        return changes;
    }

    private static bool MakePublic(MethodDefinition? method)
    {
        if (method == null || method.IsPublic)
        {
            return false;
        }

        method.IsPublic = true;
        return true;
    }

    private static bool IsExcluded(IMemberDefinition member)
    {
        if (!member.HasCustomAttributes)
        {
            return false;
        }

        foreach (CustomAttribute attribute in member.CustomAttributes)
        {
            string attributeName = attribute.AttributeType.FullName;
            if (attributeName.EndsWith("CompilerGeneratedAttribute", StringComparison.InvariantCultureIgnoreCase) ||
                attributeName.EndsWith("CompilerServices.ExtensionAttribute", StringComparison.InvariantCultureIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
