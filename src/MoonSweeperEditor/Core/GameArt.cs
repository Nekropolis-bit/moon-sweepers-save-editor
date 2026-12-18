namespace MoonSweeperEditor.Core;

/// <summary>Icons, colours and explanations shown in the UI. The explanations are the game's own English and German texts.</summary>
public static class GameArt
{
    public const string Violet = "#A684FF", Cyan = "#4FD8FF", Gold = "#FFD36B", Green = "#4CD685", Red = "#FF5A6E", Pink = "#FF7FB0", Blue = "#7FA8FF", Grey = "#9AA8BE";

    /// <summary>Own line icons, 24 × 24 units, drawn as strokes.</summary>
    public static readonly IReadOnlyDictionary<string, string> Icons = new Dictionary<string, string>
    {
        ["overview"] = "M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z M16.2 7.8l-2.1 6.3-6.3 2.1 2.1-6.3z",
        ["coins"] = "M8 14a6 6 0 1 0 0-12 6 6 0 0 0 0 12z M18.1 10.4A6 6 0 1 1 10.3 18 M7 6h1v4 M16.7 13.9l.7.7-2.8 2.8",
        ["flask"] = "M9 3h6 M10 3v6L4.6 18.2A1.9 1.9 0 0 0 6.3 21h11.4a1.9 1.9 0 0 0 1.7-2.8L14 9V3 M7.5 14.5h9",
        ["upgrades"] = "M7 11l5-5 5 5 M7 18l5-5 5 5",
        ["brush"] = "M9.1 11.9 3 18v3h3l6.1-6.1 M14 6l4 4 M10.5 9.5l8-8 4 4-8 8z",
        ["broom"] = "M20 3l-8.5 8.5 M8 10l6 6 M8 10c-1.5 3-3.5 5-6 6l6 6c1-2.5 3-4.5 6-6 M5.5 18.5l2.5-2",
        ["vacuum"] = "M3 17l4 4 3-3-4-4z M8 16l7-7 M14 5l5 5 1.5-1.5a3.54 3.54 0 0 0-5-5z",
        ["hammer"] = "M15 12l-8.5 8.5a2.1 2.1 0 0 1-3-3L12 9 M17.6 15 22 10.6 M20.9 11.7l-1.3-1.3c-.6-.6-.9-1.4-.9-2.2v-.9L16 4.6a5.6 5.6 0 0 0-3.9-1.6H9l.9.8A6.2 6.2 0 0 1 12 8.4V10l2 2h2.5l2.3 1.9",
        ["gamepad"] = "M7 8h10a5 5 0 0 1 5 5v1a4 4 0 0 1-7 2.6H9A4 4 0 0 1 2 14v-1a5 5 0 0 1 5-5z M7 11v3 M5.5 12.5h3 M16 12h.01 M18 14h.01",
        ["truck"] = "M2 6h12v11H2z M14 10h4l4 4v3h-8z M6 19.5a2 2 0 1 0 0-4 2 2 0 0 0 0 4z M17.5 19.5a2 2 0 1 0 0-4 2 2 0 0 0 0 4z",
        ["bike"] = "M5.5 19a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7z M18.5 19a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7z M5.5 15.5l4-7h5l4 7 M9.5 8.5l4 7 M14 5h3",
        ["users"] = "M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2 M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8z M22 21v-2a4 4 0 0 0-3-3.9 M16 3.1a4 4 0 0 1 0 7.8",
        ["world"] = "M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z M2 12h20 M12 2a15 15 0 0 1 4 10 15 15 0 0 1-4 10 15 15 0 0 1-4-10 15 15 0 0 1 4-10z",
        ["layers"] = "M12 2 2 7l10 5 10-5z M2 17l10 5 10-5 M2 12l10 5 10-5",
        ["box"] = "M21 8l-9-5-9 5v8l9 5 9-5z M3 8l9 5 9-5 M12 13v8",
        ["silo"] = "M12 8c5 0 8-1.3 8-3s-3-3-8-3-8 1.3-8 3 3 3 8 3z M4 5v14c0 1.7 3 3 8 3s8-1.3 8-3V5 M4 12c0 1.7 3 3 8 3s8-1.3 8-3",
        ["backup"] = "M3 12a9 9 0 1 0 3-6.7L3 8 M3 3v5h5 M12 7v5l3 2",
        ["code"] = "M16 18l6-6-6-6 M8 6l-6 6 6 6",
        ["save"] = "M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z M7 21v-8h10v8 M7 3v5h8",
        ["undo"] = "M3 7v6h6 M21 17a9 9 0 0 0-15-6.7L3 13",
        ["reload"] = "M21 12a9 9 0 1 1-2.6-6.4L21 8 M21 3v5h-5",
        ["folder"] = "M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.7-.9l-.8-1.2A2 2 0 0 0 7.9 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2z",
        ["folderplus"] = "M4 20h16a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.7-.9l-.8-1.2A2 2 0 0 0 7.9 3H4a2 2 0 0 0-2 2v13c0 1.1.9 2 2 2z M12 10v6 M9 13h6",
        ["check"] = "M5 12.5l4.5 4.5L19 7",
        ["lock"] = "M7 11V7a5 5 0 0 1 10 0v4 M5 11h14v11H5z",
        ["unlock"] = "M7 11V7a5 5 0 0 1 9.9-1 M5 11h14v11H5z",
        ["bolt"] = "M13 2 3 14h9l-1 8 10-12h-9z",
        ["star"] = "M12 2l3.1 6.3 6.9 1-5 4.9 1.2 6.8-6.2-3.2-6.2 3.2L7 14.2l-5-4.9 6.9-1z",
        ["sparkle"] = "M12 3l1.9 5.8L20 11l-6.1 2.2L12 19l-1.9-5.8L4 11l6.1-2.2z M19 3v4 M21 5h-4",
        ["warning"] = "M10.3 3.9 1.8 18a2 2 0 0 0 1.7 3h17a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z M12 9v4 M12 17h.01",
        ["info"] = "M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z M12 16v-4 M12 8h.01",
        ["trash"] = "M3 6h18 M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6 M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2 M10 11v6 M14 11v6",
        ["download"] = "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4 M7 10l5 5 5-5 M12 15V3",
        ["upload"] = "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4 M17 8l-5-5-5 5 M12 3v12",
        ["plus"] = "M12 5v14 M5 12h14",
        ["minus"] = "M5 12h14",
        ["x"] = "M18 6 6 18 M6 6l12 12",
        ["clock"] = "M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z M12 6v6l4 2",
        ["moon"] = "M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9z",
        ["width"] = "M3 12h18 M7 8l-4 4 4 4 M17 8l4 4-4 4",
        ["depth"] = "M12 3v12 M7 10l5 5 5-5 M4 20h16",
        ["reach"] = "M5 19L19 5 M10 5h9v9",
        ["flame"] = "M8.5 14.5A2.5 2.5 0 0 0 11 12c0-1.4-.5-2-1-3-1.1-2.1-.2-4 2-6 .5 2.5 2 4.9 4 6.5 2 1.6 3 3.5 3 5.5a7 7 0 1 1-14 0c0-1.2.4-2.3 1-3.3.3 1.6 1.4 2.8 2.5 2.8z",
        ["boots"] = "M7 3v11l-3 3v4h16v-3l-5-3-2-3V3z M4 17h6",
        ["eye"] = "M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12z M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z",
        ["lamp"] = "M12 16a4 4 0 1 0 0-8 4 4 0 0 0 0 8z M12 2v2 M12 20v2 M4.9 4.9l1.4 1.4 M17.7 17.7l1.4 1.4 M2 12h2 M20 12h2 M6.3 17.7l-1.4 1.4 M19.1 4.9l-1.4 1.4",
        ["backpack"] = "M4 10a4 4 0 0 1 4-4h8a4 4 0 0 1 4 4v10a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2z M9 6V4a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2 M8 21v-5a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v5 M8 10h8",
        ["map"] = "M9 3 3 6v15l6-3 6 3 6-3V3l-6 3z M9 3v15 M15 6v15",
        ["run"] = "M15 5a2 2 0 1 0 0-4 2 2 0 0 0 0 4z M4 17l4 1 2-4 M15 22v-5l-4-3 1.5-6 M7 11V8.5l5.5-.5 3 3 4 1",
        ["jump"] = "M12 5a2 2 0 1 0 0-4 2 2 0 0 0 0 4z M7 12l5-5 5 5 M12 7v8 M8 21l4-6 4 6",
        ["exo"] = "M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2 M12 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8z M2 12h2 M20 12h2",
        ["magnet"] = "M5 3v8a7 7 0 0 0 14 0V3h-4v8a3 3 0 0 1-6 0V3z M5 7h4 M15 7h4",
        ["throw"] = "M3 19C5 10 11 6 19 7 M15 3l4 4-4 4",
        ["belt"] = "M3 8h18v7H3z M8 8l2 7 M14 8l2 7 M6 19h.01 M12 19h.01 M18 19h.01",
        ["percent"] = "M19 5L5 19 M6.5 9a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5z M17.5 20a2.5 2.5 0 1 0 0-5 2.5 2.5 0 0 0 0 5z",
        ["trophy"] = "M6 9H4.5a2.5 2.5 0 0 1 0-5H6 M18 9h1.5a2.5 2.5 0 0 0 0-5H18 M4 22h16 M10 14.7V17c0 .6-.5 1-1 1.2C7.9 18.8 7 20.2 7 22 M14 14.7V17c0 .6.5 1 1 1.2 1.2.6 2 2 2 3.8 M18 2H6v7a6 6 0 0 0 12 0z",
        ["trend"] = "M3 17l6-6 4 4 8-8 M15 7h6v6",
        ["robot"] = "M5 9h14v10H5z M12 9V5 M12 5a1 1 0 1 0 0-2 1 1 0 0 0 0 2z M9 13v2 M15 13v2 M2 13v3 M22 13v3",
        ["press"] = "M4 3h16v5H4z M9 8v5h6V8 M6 17h12v4H6z",
        ["factory"] = "M3 21V10l6 4v-4l6 4V5h6v16z M7 17h.01 M12 17h.01 M17 17h.01",
        ["home"] = "M3 10.5 12 3l9 7.5 M5 9v12h14V9 M10 21v-6h4v6",
        ["flag"] = "M5 22V3 M5 4h13l-3 4.5 3 4.5H5",
        ["battery"] = "M3 7h15v10H3z M21 11v2 M7 10v4 M11 10v4",
        ["gauge"] = "M12 14l4-4 M3.3 19a10 10 0 1 1 17.4 0",
        ["joystick"] = "M12 15V8 M12 8a3 3 0 1 0 0-6 3 3 0 0 0 0 6z M4 15h16v6H4z",
        ["gear"] = "M12 15.5a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7z M12 2v3 M12 19v3 M2 12h3 M19 12h3 M4.9 4.9l2.1 2.1 M17 17l2.1 2.1 M4.9 19.1L7 17 M17 7l2.1-2.1",
        ["solar"] = "M4 5h16l2 11H2z M3 10.5h18 M9.5 5l-1 11 M14.5 5l1 11 M12 16v4 M8 20h8",
        ["split"] = "M3 12h6 M9 12c4 0 4-6 8-6h4 M9 12c4 0 4 6 8 6h4 M18 3l3 3-3 3 M18 15l3 3-3 3",
        ["grid"] = "M3 3h7v7H3z M14 3h7v7h-7z M14 14h7v7h-7z M3 14h7v7H3z",
        ["puzzle"] = "M4 8h4a2.5 2.5 0 1 1 5 0h5v5a2.5 2.5 0 1 1 0 5v3H4z",
        ["globe2"] = "M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z M2 12h20",
    };

    static readonly Dictionary<string, (string Icon, string En, string De)> NodeArt = new()
    {
        ["clean.width"] = ("width", "Wider cleaning heads on every tool: each stroke clears a wider strip.",
            "Breitere Reinigungsköpfe an jedem Werkzeug: Jeder Zug säubert einen breiteren Streifen."),
        ["clean.depth"] = ("depth", "Deeper heads: more ground covered when you sweep sideways.",
            "Tiefere Köpfe: mehr Fläche beim seitlichen Kehren."),
        ["clean.reach"] = ("reach", "Telescoping tool arms: clean dust further away.",
            "Teleskop-Werkzeugarme: Du erreichst Staub, der weiter weg liegt."),
        ["clean.surge"] = ("bolt", "Tuned heads at the limit of the suit's power: wider, deeper and further.",
            "Getunte Köpfe am Leistungslimit des Anzugs: breiter, tiefer und weiter."),
        ["clean.compactor"] = ("press", "Packs collected dust tighter: every tool's container holds more.",
            "Verdichtet gesammelten Staub: Jeder Werkzeugbehälter fasst mehr."),
        ["clean.autopack"] = ("box", "While cleaning, a full tool packs a dust capsule into your backpack. If the pack is full, the dust stays in the tool.",
            "Beim Reinigen packt ein volles Werkzeug eine Staubkapsel in deinen Rucksack. Ist der Rucksack voll, bleibt der Staub im Werkzeug."),
        ["eco.payout"] = ("coins", "Better contracts for lunar dust: more money for every kilogram launched.",
            "Bessere Verträge für Mondstaub: mehr Geld für jedes Kilogramm, das ins All geht."),
        ["eco.bounty"] = ("trophy", "A bonus each time you finish cleaning a whole region.",
            "Ein Bonus für jeden komplett gereinigten Abschnitt."),
        ["eco.discount"] = ("percent", "Bulk deals: tools and container upgrades cost less.",
            "Mengenrabatt: Werkzeuge und Behälter-Upgrades kosten weniger."),
        ["eco.exchange"] = ("trend", "A seat on the lunar dust exchange: the best price for every launch.",
            "Ein Sitz an der Mondstaubbörse: der beste Preis für jeden Start."),
        ["gear.belt"] = ("grid", "Start with two quick slots. Each upgrade adds a slot for tools or cargo, up to six.",
            "Du startest mit zwei Schnellslots. Jedes Upgrade bringt einen Slot für Werkzeuge oder Fracht dazu, bis zu sechs."),
        ["gear.boots"] = ("boots", "Boots that pull you down as hard as Earth does: low hops, quick landings and sure footing. Switch them on and off any time.",
            "Stiefel, die dich so stark nach unten ziehen wie die Erde: flache Hüpfer, schnelle Landungen und sicherer Stand. Jederzeit ein- und ausschaltbar."),
        ["gear.jetpack"] = ("flame", "Hold Jump to rise. Release to stop thrust. Fuel refills on the ground. Each upgrade adds one second.",
            "Halte die Sprungtaste zum Aufsteigen. Lass sie los, um den Schub zu stoppen. Am Boden füllt sich der Tank. Jede Verbesserung bringt eine Sekunde mehr."),
        ["gear.nightvision"] = ("eye", "Goggles that light up the lunar night like day, so you can see the ground and your base far past the lamp's beam. The helmet lamp's key goes round lamp, goggles and off.",
            "Eine Brille, die die Mondnacht taghell macht: So siehst du den Boden und deine Basis weit über den Lichtkegel der Lampe hinaus. Die Taste der Helmlampe wechselt zwischen Lampe, Brille und aus."),
        ["gear.minimap"] = ("map", "Light grey shows remaining dust. Spot machines, power equipment, stations and crewmates at three zoom levels.",
            "Der verbleibende Staub erscheint hellgrau. Finde Maschinen, Stromanlagen, Stationen und Crewmitglieder mit drei Zoomstufen."),
        ["suit.stride"] = ("run", "Leg servos tuned for lunar gravity: you walk and run faster.",
            "Beinservos für Mondschwerkraft getunt: Du gehst und läufst schneller."),
        ["suit.jump"] = ("jump", "Stronger leg thrust: jump higher.",
            "Mehr Sprungkraft in den Beinen: Du springst höher."),
        ["suit.lamp"] = ("lamp", "A better lamp on your helmet: brighter, whiter, wider, further and steady. You start with the suit's flickering surplus lamp.",
            "Eine bessere Lampe für deinen Helm: heller, weißer, breiter, weiter und ruhig. Zu Beginn hast du die flackernde Restposten-Lampe des Anzugs."),
        ["suit.exo"] = ("exo", "A full exoskeleton: faster on foot and higher jumps.",
            "Ein komplettes Exoskelett: schneller zu Fuß und höhere Sprünge."),
        ["suit.pack"] = ("backpack", "A bigger pack on your suit: another row of slots.",
            "Ein größerer Rucksack für deinen Anzug: eine weitere Reihe Plätze."),
        ["logi.transfer"] = ("download", "Faster dust valves: deposit at stations and the Collector in less time.",
            "Schnellere Staubventile: Du gibst an Stationen und am Sammler schneller ab."),
        ["logi.tether"] = ("magnet", "A magnetic tether: pick up and empty capsules from further away.",
            "Eine Magnetleine: Kapseln aus größerer Entfernung aufnehmen und leeren."),
        ["logi.throw"] = ("throw", "Arm servos: throw capsules further.",
            "Armservos: Du wirfst Kapseln weiter."),
        ["logi.express"] = ("clock", "Priority docking: deposits take half the time again.",
            "Vorrang beim Andocken: Abgeben geht noch mal doppelt so schnell."),
        ["logi.belts"] = ("belt", "Faster belts for the whole crew. Each level unlocks the next belt Mark: build it new, or bring a belt you have up to it with the building tool.",
            "Schnellere Bänder für die ganze Crew. Jede Stufe schaltet die nächste Band-Mark frei: Bau sie neu oder rüste ein vorhandenes Band mit dem Bauwerkzeug darauf auf."),
    };

    static readonly Dictionary<string, (string Icon, string En, string De)> VehicleUpgradeArt = new()
    {
        ["vehicle.motor"] = ("gauge", "Retuned wheel motors: a higher top speed, and quicker to reach it.",
            "Neu abgestimmte Radmotoren: höhere Höchstgeschwindigkeit, schneller erreicht."),
        ["vehicle.hopper"] = ("silo", "A bigger dust hopper: more dust before you have to unload.",
            "Ein größerer Staubbunker: mehr Staub, bevor du entladen musst."),
        ["vehicle.turbo"] = ("flame", "An overdrive for the motors: boost pushes it further past its cruising speed.",
            "Ein Overdrive für die Motoren: Mit Boost geht's noch weiter über die Reisegeschwindigkeit hinaus."),
        ["vehicle.cruise"] = ("clock", "Holds the speed you set, so you can steer and sweep without holding the throttle. S or the brake lets go.",
            "Hält die eingestellte Geschwindigkeit, damit du lenken und kehren kannst, ohne Gas zu geben. S oder die Bremse schaltet ihn ab."),
        ["vehicle.sweepers"] = ("vacuum", "Set the intake's suction while sweeping: higher sweeps a wider strip but holds the vehicle to a lower speed.",
            "Stell die Saugleistung beim Kehren ein: Mehr Saugkraft kehrt einen breiteren Streifen, drosselt aber das Tempo."),
        ["vehicle.unload"] = ("download", "Wider hopper gates unload dust into the silo faster.",
            "Breitere Klappen beschleunigen das Entladen des Staubs ins Silo."),
        ["vehicle.lights"] = ("lamp", "Brighter, wider headlights that reach further across the night side.",
            "Hellere, breitere Scheinwerfer, die auf der Nachtseite weiter reichen."),
    };

    static string Text(string en, string de) => Loc.Instance.Language == UiLanguage.German ? de : en;

    public static string NodeIcon(string id) => NodeArt.TryGetValue(id, out var a) ? a.Icon : "puzzle";
    public static string NodeInfo(string id) => NodeArt.TryGetValue(id, out var a) ? Text(a.En, a.De) : "";
    public static string VehicleUpgradeIcon(string id) => VehicleUpgradeArt.TryGetValue(id, out var a) ? a.Icon : "gear";
    public static string VehicleUpgradeInfo(string id) => VehicleUpgradeArt.TryGetValue(id, out var a) ? Text(a.En, a.De) : "";

    /// <summary>Sections of the Upgrades page in display order (Loc key, icon, colour).</summary>
    public static readonly IReadOnlyList<(string Key, string Icon, string Accent)> NodeSections =
        [("CatClean", "broom", Violet), ("CatSuit", "exo", Cyan), ("CatGear", "backpack", Green), ("CatLogi", "belt", Blue), ("CatEco", "coins", Gold), ("CatMod", "puzzle", Pink)];

    /// <summary>Stages of the Research page: the material that the projects cost.</summary>
    public static readonly IReadOnlyList<(string Key, string Icon, string Accent)> ResearchSections =
        [("MatDust", "moon", Violet), ("MatSand", "silo", Gold), ("MatStone", "box", Blue), ("MatGravel", "gear", Pink), ("MatGlass", "flask", Cyan), ("MatPanels", "grid", Green)];

    public static readonly IReadOnlyList<(string Key, string Icon, string Accent)> ToolSections =
        [("ToolsBrushes", "broom", Violet), ("ToolsVacuums", "vacuum", Cyan), ("ToolsDevices", "hammer", Gold), ("CatMod", "puzzle", Pink)];

    public static string ToolSection(string id) => id switch
    {
        "angled_edge_brush" or "handheld_vacuum" or "handheld_vacuum_mk2" => "ToolsVacuums",
        "building_tool" or "robot_controller" => "ToolsDevices",
        _ => GameData.IsGameTool(id) ? "ToolsBrushes" : "CatMod",
    };

    public static string ToolIcon(string id) => id switch
    {
        "building_tool" => "hammer",
        "robot_controller" => "gamepad",
        "angled_edge_brush" or "handheld_vacuum" or "handheld_vacuum_mk2" => "vacuum",
        "household_broom" or "wide_broom" or "extra_wide_broom" => "broom",
        _ => GameData.IsGameTool(id) ? "brush" : "puzzle",
    };

    public static string VehicleIcon(int kind) => kind switch { 3 => "bike", 4 => "users", 0 => "broom", 21 => "vacuum", 22 => "factory", _ => "truck" };

    public static string ObjectIcon(int kind) => kind switch
    {
        10 => "box", 11 or 12 or (>= 199 and <= 201) => "split", 91 or 92 or 99 or 197 => "robot", >= 93 and <= 95 => "solar", 96 => "gauge",
        97 or 196 => "press", 98 or 211 => "home", 100 => "magnet", 193 => "joystick", 194 => "gear", 195 or 216 => "flame", 198 => "flask",
        202 => "silo", 212 or 213 => "download", 214 => "bolt", 215 => "battery", 217 => "flag", 218 => "box", _ => "layers",
    };

    public static string StorageIcon(string kindKey) => kindKey switch { "KindSilo" => "silo", "KindGarage" => "truck", "KindDock" => "home", "KindRobot" => "robot", "KindCatcher" => "magnet", _ => "box" };

    public static string ResearchIcon(string id) => id switch
    {
        "brushes" or "telescopic" => "brush", "brooms" or "widebrooms" or "extrawide" => "broom", "packaging" => "box",
        "decks" or "finishes" => "layers", "suit1" or "suit2" or "exo" => "exo", "junctions" or "junctions3" or "sorter" => "split",
        "robots1" or "robots2" or "joonas" or "satellite" => "robot", "garage" or "buildkit" or "levels" => "home", "market1" => "percent",
        "energy" => "bolt", "chamber" => "gauge", "rideon" or "lunar" or "crawler" or "leviathan" or "collector2" => "truck", "mega" or "handvac" or "handvac2" => "vacuum",
        "solartwin" or "solartracker" => "solar", "containers2" or "prohandling" or "storage" => "silo", "press" or "forming" => "press",
        "catwalks1" => "grid", "transport" => "bike", "crusher" => "gear", "exchange" => "trend", "furnace" => "flame", "tuning3" => "gauge",
        "express" or "hyper" => "belt", _ => "flask",
    };
}
