# Oxide.Publicize.MSBuild

Makes the private members of game assemblies public at build time, so plugins and extensions can use them without reflection.

```xml
<ItemGroup>
  <PackageReference Include="Oxide.Publicize.MSBuild" Version="2.0.*" />
  <!-- Use Publicize instead of Reference for the files you want publicized -->
  <Publicize Include="$(ManagedDir)\Assembly-CSharp.dll" Private="false" />
  <!-- Or name a reference that comes from somewhere else, such as a package -->
  <Publicize Include="Facepunch.Console" />
</ItemGroup>
```

Listed references are publicized into `obj/` and the compiler uses those copies, while the originals are still what gets copied to the output. `IgnoresAccessChecksTo` (modern .NET) and `SkipVerification` (Mono, for .NET Framework targets) are added so the access also works at runtime.

Requires the .NET SDK 8 or later.
