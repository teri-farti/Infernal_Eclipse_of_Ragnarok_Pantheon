using System;
using Microsoft.Xna.Framework;
using IEoOC.Compatibility.WorldGen;
using IEoOC.Rebalance;
using IEoOC.Multiplayer;

static void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
}

var window = new QuarantineWindow();
var key = ("Addon", 7, 5);
long Error(long at) => window.Fail(key, at, 2, 100, 500);
Check(Error(0) == 0 && Error(100) == 0 && Error(101) == 601, "sliding boundary");
Check(!window.Blocked(("Addon", 8, 5), 102) && !window.Blocked(("Addon", 7, 6), 102), "scope");
Check(window.Blocked(key, 600) && !window.Blocked(key, 601), "expiry");
Check(Error(602) == 0 && Error(603) == 1603, "backoff");
window.Reset(5);
Check(!window.Blocked(key, 604), "manual reset");
Console.WriteLine("QuarantineWindow OK");
Check(Math.Abs(BalanceMath.Cap(.42f, .21f) - .28f) < .00001, "cap");
Check(BalanceMath.Cap(-.3f, .21f) == -.3f && BalanceMath.Cap(.21f, .21f) == .21f, "knee");
Check(BalanceMath.Scale(int.MaxValue, 5) > 0 && BalanceMath.Scale(5, 1) == 5, "safe scaling");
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
Console.WriteLine("ReservationMap, ShiftPlacer, WorldSize OK");
