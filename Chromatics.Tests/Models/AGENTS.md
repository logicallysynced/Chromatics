# Model tests

Checks that the palette model covers the game's data and keeps users' colours.

Parent: [tests guide](../AGENTS.md). Code under test: [Models](../../Chromatics/Models/AGENTS.md).

**Belongs here:** palette coverage and field rename migrations.
**Does not belong here:** palette file version compatibility, which is in [Helpers](../Helpers/AGENTS.md).

## Files

- `JobCoverageTests.cs`: every job has base and highlight colours, in the palette and the legacy file format.
- `PaletteRenameMigrationTests.cs`: colours saved under old weather field names still load, and old names are not saved again.
- `WeatherCoverageTests.cs`: every game weather name resolves to a palette field.

## Rules

- The weather list is written by hand from the game's Weather sheet. Add new weather to it.
- Jobs come from Sharlayan's job enum, so a Sharlayan upgrade can make these tests fail until colours exist.
