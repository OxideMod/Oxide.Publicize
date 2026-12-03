using System;
using System.Collections.Generic;

namespace Oxide.Publicize;

public sealed class PublicizeOptions
{
    public IReadOnlyCollection<string> SearchDirectories { get; set; } = Array.Empty<string>();

    public Action<string>? Log { get; set; }

    public Action<string, Exception>? OnError { get; set; }
}
