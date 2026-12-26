using System;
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
