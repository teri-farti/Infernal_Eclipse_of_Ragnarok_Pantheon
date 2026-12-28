using System;
using System.Linq;
using Microsoft.Xna.Framework;
using IEoOC.Compatibility.WorldGen;
using IEoOC.Rebalance;
using IEoOC.Multiplayer;
using IEoOC.Optimization;

if (args is ["--localization", .. var files]) {
    LocalizationTests.Validate(files);
    return;
}

static void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
}

static string? Suspect(string log) => IEoOC.Protection.BootHistory.Read(new System.IO.StringReader(log));
var perf = new FrameMetrics();
perf.Reset(0, 0, 0);
for (int i = 0; i < 99; i++) Check(!perf.Add(5), "premature FPS update");
Check(perf.Add(55) && Math.Abs(perf.Low - 1000d / 55) < 1e-6 && perf.Milliseconds == 5.5, "1% low includes stalls");
perf.Reset(2, 1, 0);
for (int i = 1; i <= 150; i++) {
    for (int j = 0; j < 50; j++)
        if (perf.Add(10)) perf.SampleGc(i + 2, i / 2 + 1, i / 10);
}
Check(perf.Gc == (120, 60, 12) && perf.Fps == 100 && perf.Low == 100, "GC rolling minute and frame eviction");
var budget = new FrameBudget();
for (int i = 0; i < 165; i++) budget.Observe(1000d / 165);
Check(budget.Pressure == 0 && !budget.ReduceBloom, "165 FPS budget");
budget.Observe(700);
Check(!budget.ReduceBloom, "isolated stall must not resize bloom");
for (int i = 0; i < 200; i++) budget.Observe(16);
Check(budget.Pressure == 1 && budget.ReduceBloom, "sustained overload");
for (int i = 0; i < 900; i++) budget.Observe(7);
Check(budget.Pressure == 0 && !budget.ReduceBloom, "budget recovery");
long beforeFrames = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 10000; i++) {
    budget.Observe(10);
    if (perf.Add(10)) perf.SampleGc(152, 76, 15);
}
Check(beforeFrames == GC.GetAllocatedBytesForCurrentThread(), "frame metrics or budget allocated");
Check(Suspect("[tML]: Во время загрузки мода BrokenMod произошла ошибка. v1.2\nException: failed") == "Mod/BrokenMod", "Russian loader error");
Check(Suspect("[tML]: An error occurred while loading BrokenMod v1.2\n[tML]: Setting up: Other (Other)") == "Mod/BrokenMod", "disabled mod diagnosis");
Check(Suspect("[tML]: Настройка ресурсов: Example (Name) v1") == "Mod/Example", "last stage");
Check(Suspect("[Other]: An error occurred while loading Fake") == null, "unrelated log line");
Console.WriteLine("BootHistory OK");
Check(IEoL.Core.PowerProfileDetector.IsHandheld("Galileo") &&
    IEoL.Core.PowerProfileDetector.IsHandheld("ROG ALLY RC71L") &&
    !IEoL.Core.PowerProfileDetector.IsHandheld("Desktop"), "Linux handheld models");
Check(IEoL.Core.PowerProfileDetector.FromEstimate(-2) == false &&
    IEoL.Core.PowerProfileDetector.FromEstimate(-1) == null &&
    IEoL.Core.PowerProfileDetector.FromEstimate(0) == true &&
    IEoL.Core.PowerProfileDetector.FromEstimate(120) == true &&
    IEoL.Core.PowerProfileDetector.FromEstimate(double.NaN) == null, "macOS power readings");
Console.WriteLine("Power estimates OK");

var audio = new IEoOC.Optimization.AudioChannelBudget<int>();
float Admit(uint tick, float pressure = 0, bool low = false, float distance = 0) =>
    audio.Admit("shot", tick, distance * distance, .6f, low, true, pressure);
Check(Admit(0, 1) == 1 && Admit(0, distance: 3000) == 0, "first shot / distance");
audio.Track(1, "shot", uint.MaxValue, .6f);
Check(Admit(0) == 0 && Admit(2, low: true) == 0 && Admit(2, 1) < Admit(2), "wrap, cooldown and ducking");
audio.Track(2, "shot", 3, .6f);
Check(Admit(12, low: true) == 0 && Admit(12) > 0, "per-style limit");
audio.Update(id => id == 1);
Check(Admit(12, low: true) > 0, "reclaimed channel");
audio.Clear();
for (int i = 0; i < 16; i++) audio.Track(i, "fx" + i, 0, 1);
Check(Admit(1, low: true) == 0 && Admit(1) is > 0 and < .5f, "profile limit and soft knee");
for (int i = 0; i < 160; i++) audio.Update(_ => false);
Check(Admit(200) > .99f, "limiter release");
Console.WriteLine("AudioChannelBudget OK");

var window = new QuarantineWindow();
var key = ("Addon", 7, 5);
long Error(long at) => window.Fail(key, at, 2, 100, 500);
Check(Error(0) == 0 && Error(100) == 0 && Error(101) == 601, "sliding boundary");
Check(!window.Blocked(("Addon", 8, 5), 102) && !window.Blocked(("Addon", 7, 6), 102), "scope");
Check(window.Blocked(key, 600) && !window.Blocked(key, 601), "expiry");
Check(Error(602) == 0 && Error(603) == 1603, "backoff");
window.Reset(5);
Check(!window.Blocked(key, 604), "manual reset");
Check(Error(700) == 0 && Error(701) == 1201, "peer reset clears penalty");
Check(Error(1202) == 0 && Error(1203) == 2203, "second timeout");
Check(Error(602204) == 0 && Error(602205) == 602705, "idle penalty decay");
Check(window.Fail(("Other", 7, 5), 602204, 2, 100, 500) == 0, "mod isolation");
Console.WriteLine("QuarantineWindow OK");
Check(Math.Abs(BalanceMath.Cap(.42f, .21f) - .28f) < .00001, "cap");
Check(BalanceMath.Cap(-.3f, .21f) == -.3f && BalanceMath.Cap(.21f, .21f) == .21f, "knee");
Check(BalanceMath.Scale(int.MaxValue, 5) > 0 && BalanceMath.Scale(5, 1) == 5, "safe scaling");
Check(BalanceMath.Cap(float.NaN, .2f) == 0 && BalanceMath.Cap(float.PositiveInfinity, .2f) == 0, "finite cap");
Check(BalanceMath.Scale(int.MaxValue, float.MaxValue) == int.MaxValue / 4, "scaled upper bound");
Console.WriteLine("Balance OK");
var map = new ReservationMap(400, 200, 3);
Zone Plan(string name, int x) => new(name, "A", 10, new Rectangle(x, 100, 20, 20), ZoneStatus.Missing);
Check(map.Reserve(Plan("a", 50), 100, 120).Status == ZoneStatus.OK, "first placement");
var moved = map.Reserve(Plan("b", 65), 100, 120);
Check(moved.Status == ZoneStatus.Shifted && moved.Bounds == new Rectangle(73, 100, 20, 20), "nearest free slot");
Check(map.Reserve(Plan("b", 170), 100, 120) == moved, "do not reallocate the same landmark");
var islands = new MarkerClusters();
islands.Add(31, 34);
islands.Add(32, 34);
islands.Add(32, 35);
islands.Add(125, 35);
var parts = islands.Components();
Check(parts.Length == 2 && parts[0] == new Rectangle(31, 34, 2, 2), "group connected bricks only");
var coast = new ReservationMap(400, 200, 3);
var ruins = new Zone("gathic", "Redemption", 80, parts[0], ZoneStatus.OK) { Outliers = parts[1..] };
coast.Zones.Add(ruins.Key, ruins);
Check(!coast.Free(parts[1], "lab") && coast.Free(new Rectangle(64, 34, 20, 10), "lab"), "reserve satellites and retain gaps");
var dungeon = new Zone("dungeon", "Terraria", 100, new Rectangle(90, 20, 70, 60), ZoneStatus.OK);
coast.Zones.Add(dungeon.Key, dungeon);
Check(coast.Intersections(ruins).Single() == "dungeon" &&
    !coast.Intersections(ruins with { DungeonTiles = 0 }).Any() &&
    coast.Intersections(ruins with { DungeonTiles = 1 }).Any(), "unknown, separated and touching footprints");
coast.Zones.Clear();
var maze = dungeon with { Key = "homeward", Owner = "ContinentOfJourney" };
var depths = dungeon with { Key = "depths", Owner = "ThoriumMod" };
coast.Zones.Add(maze.Key, maze);
coast.Zones.Add(depths.Key, depths);
foreach (int? gap in new int?[] { null, -1, 0, 6, 152 }) {
    coast.CoastalGap = gap;
    bool conflict = gap is null or < 0;
    Check(coast.Intersections(maze).Any() == conflict && coast.Intersections(depths).Any() == conflict,
        $"coastal overlap in both directions, gap={gap}");
}
Check(coast.Intersections(dungeon).Count() == 2, "coastal gap applies only to the two coastal markers");
coast.Zones.Clear();
coast.Zones.Add("altar", dungeon with { Key = "altar" });
coast.Zones.Add("temple", dungeon with { Key = "temple" });
Check(!coast.Intersections(coast.Zones["altar"]).Any(), "altar belongs in temple");
Check(!map.Inside(new Rectangle(int.MaxValue, 30, 80, 80)), "bounds overflow");
Check(map.Reserve(Plan("c", 160), 100, 119).Status == ZoneStatus.Missing, "same layer");
Check(map.Reserve(Plan("d", 180), 100, 120, r => r.X >= 200).Status == ZoneStatus.Missing, "same side");
Check(WorldSizeAdapter.Padding(4200, 1200, 20) == 10 && WorldSizeAdapter.Padding(6400, 1800, 20) == 15, "padding");
var east = map.Reserve(Plan("east", 270), 90, 150, r => r.Y > 105);
Check(east.Bounds.Y == 106 && east.Bounds.X == 270, "closest terrain match");
Check(map.Reserve(Plan("locked", 240), 100, 120, r => false).Status == ZoneStatus.Missing, "blocked terrain");
Check(double.IsPositiveInfinity(WorldSizeAdapter.Crowding(0, 0, 23)), "invalid dimensions");
Check(WorldSizeAdapter.Crowding(4200, 1200, 23) > WorldSizeAdapter.Crowding(6400, 1800, 23), "crowding");
Check(!WorldSizeAdapter.Crowded(4200, 1200, WorldSizeAdapter.Crowding(4200, 1200, 0)), "vanilla Small");
Check(WorldSizeAdapter.Crowded(4200, 1200, WorldSizeAdapter.Crowding(4200, 1200, 4)), "modded Small");
Check(WorldSizeAdapter.Crowded(6400, 1800, WorldSizeAdapter.Crowding(6400, 1800, 15)), "full Medium");
Check(!WorldSizeAdapter.Crowded(8400, 2400, 1), "Large");
Console.WriteLine("ReservationMap, ShiftPlacer, WorldSize OK");
foreach (var (w, h) in new[] { (4200, 1200), (6400, 1800), (8400, 2400) }) {
    var tight = new ReservationMap(w, h, WorldSizeAdapter.Padding(w, h, 20));
    int probes = 0;
    var missing = tight.Reserve(Plan("tight", 150), 100, 120, r => {
        Check(tight.Inside(r) && r.Y == 100 && r.Right <= w / 2, "search escaped layer");
        probes++;
        return false;
    });
    Check(missing.Status == ZoneStatus.Missing && probes == w / 2 - 29, "one visit per candidate");
    Check(tight.Reserve(Plan("invalid", 50), int.MinValue, int.MinValue).Status == ZoneStatus.Missing,
        "invalid layer overflow");
}
Console.WriteLine("Exhausted Small/Medium/Large layers OK");
LocalizationTests.Validate();
