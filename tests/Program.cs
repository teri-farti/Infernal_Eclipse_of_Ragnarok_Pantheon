using System;
using Microsoft.Xna.Framework;
using IEoOC.Compatibility.WorldGen;
using IEoOC.Rebalance;
using IEoOC.Multiplayer;

static void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
}

static string? Suspect(string log) => IEoOC.Protection.BootHistory.Read(new System.IO.StringReader(log));
Check(Suspect("[tML]: Во время загрузки мода BrokenMod произошла ошибка. v1.2\nException: failed") == "Mod/BrokenMod", "Russian loader error");
Check(Suspect("[tML]: An error occurred while loading BrokenMod v1.2\n[tML]: Setting up: Other (Other)") == "Mod/BrokenMod", "disabled mod diagnosis");
Check(Suspect("[tML]: Настройка ресурсов: Example (Name) v1") == "Mod/Example", "last stage");
Check(Suspect("[Other]: An error occurred while loading Fake") == null, "unrelated log line");
Console.WriteLine("BootHistory OK");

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
LocalizationTests.Validate();
