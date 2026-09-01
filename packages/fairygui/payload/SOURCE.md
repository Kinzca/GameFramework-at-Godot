# FairyGUI Godot Runtime Source

Source: `https://github.com/sagasarate/FairyGUI-godot`

Pinned revision used for local staging: `faa7c9ee723b99f0f14e349707c6daa28f18af01`

This addon is staged as a local Project Default UI middleware candidate. The upstream source is a Godot C# FairyGUI runtime, not a production-ready Godot editor addon package. `plugin.cfg` and `plugin.gd` are provided so Godot can recognize and enable the local addon while the runtime compatibility gate is verified.

Local compatibility patch:

- `fgui/UI/GLoader.cs` disambiguates `HttpClient` as `Godot.HttpClient` for Godot 4.7 C#.

Boundary:

- Core framework contracts must not depend on FairyGUI types.
- FairyGUI remains Project Default middleware behind `IUiService`.
- Visual runtime proof still requires Godot editor enable/import and the Loading -> Start/Home -> Game/Guide walkthrough.
