# RGB.NET 4.0 side project

Runs the app's effects on RGB.NET 4.0 while the app itself still uses 3.2. It is temporary. When the app moves, `Compat` goes into [Chromatics](../Chromatics/AGENTS.md) and `Tests` into [Chromatics.Tests](../Chromatics.Tests/AGENTS.md), and this project is deleted.

Parent: [repo guide](../AGENTS.md).

**Belongs here:** code that only builds on 4.0, and its tests.
**Does not belong here:** effects. They stay in [Decorators](../Chromatics/Extensions/RGB.NET/Decorators/AGENTS.md), and this project compiles those same files.

Child guides: [Compat](Compat/AGENTS.md), [Tests](Tests/AGENTS.md).

```
dotnet test --project Chromatics.RgbNet4/Chromatics.RgbNet4.csproj
```

## Rules

- Nothing here ships. The app and the harness must not reference this project.
- Pin the exact prerelease. Run every test here when you change it.
- A change to an effect must pass its recording on both versions.
- RGB.NET 4.0 is LGPL. Use the packages and never copy its source.
