# Tests

xUnit v3 on Microsoft.Testing.Platform. `global.json` turns that runner on.

Parent: [repo guide](../AGENTS.md).

**Belongs here:** automated tests for the app, and checks on its locale files and guides.
**Does not belong here:** app code, which goes in [Chromatics](../Chromatics/AGENTS.md); manual effect testing, which uses the [decorator harness](../Chromatics.DecoratorHarnessUI/AGENTS.md).

```
./test.cmd
dotnet test --project Chromatics.Tests/Chromatics.Tests.csproj --filter-class "*MappingLayersTests"
```

## Child guides

[Core](Core/AGENTS.md), [Docs](Docs/AGENTS.md), [Effects](Effects/AGENTS.md), [Extensions](Extensions/AGENTS.md), [Helpers](Helpers/AGENTS.md), [Localization](Localization/AGENTS.md), [Mapping](Mapping/AGENTS.md), [Models](Models/AGENTS.md), [ViewModels](ViewModels/AGENTS.md).

## Files

- `TestConfigFolder.cs`: sends everything the tests save to a temporary folder.
- `TestConfigFolderTests.cs`: the real settings folder is out of reach.

## Rules

- A bug fix comes with a test that fails without it. Mention the Sentry id if there is one.
- Never touch the user's real files. Every run already saves to a temporary folder. A test that reads back what it saved uses its own `TestConfigFolder`. Nothing may point the app at the real folder again, not even at the end of a test, because other saves can still be running.
- Tests that use `MappingLayers` share static state. Mark the class `[Collection("MappingLayers")]` so they run one at a time.
- Pass `TestContext.Current.CancellationToken` to async calls that accept a token.
- Tests must pass with no game, no RGB hardware and no internet. Use a local simulator for network devices, as `NanoleafSimulator` does.
- Folders mostly follow the app's folders.

## Tests that guard data

| Test | Fails when |
|---|---|
| `LocaleCompletenessTests` | a locale is missing an English key |
| `JobCoverageTests`, `WeatherCoverageTests` | a job or weather has no colours |
| `PaletteRenameMigrationTests`, `PaletteCompatibilityTests` | an old palette no longer loads properly |
| `FileOperationsMigrationTests` | files from older versions no longer migrate |

## References

The project references our `RGB.NET.Core.dll` and the Sharlayan package directly, because neither flows through from the app project. Keep the Sharlayan version the same in both.
