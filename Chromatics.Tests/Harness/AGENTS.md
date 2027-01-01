# Harness tests

Tests for the [decorator harness](../../Chromatics.DecoratorHarnessUI/AGENTS.md). Parent: [tests](../AGENTS.md).

**Belongs here:** tests for the harness list, settings and printed code.
**Does not belong here:** how an effect looks, which goes in [Effects](../Effects/AGENTS.md).

## Files

- `HarnessEffectsTests.cs`: every decorator is in the list with known settings, an unchanged effect plays as it does in the app, the printed code compiles to the same catalog entry, and the harness stays off the user's settings.
- `VirtualKeyboardTests.cs`: the virtual keyboard has every key the app knows, and none overlap.

## Rules

- The printed code is compiled with Roslyn. That package is for tests only.
- Mark classes that play effects `[Collection("Effects")]`. They share `EffectRandom`.
