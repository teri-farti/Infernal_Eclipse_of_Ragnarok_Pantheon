"""Regression checks for the Workshop audit, without starting Terraria."""
import tempfile
import unittest
from pathlib import Path

from inspect_workshop_88 import log_summary, pass_order, verify_assets


class InspectorTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.path = Path(directory.name) / "probe.log"

    def counts(self, text):
        self.path.write_text(text, encoding="utf-8-sig")
        return log_summary(self.path)["counts"]

    def test_conflicting_detours(self):
        hook = "[Worker/DEBUG] [tML]: Hook Mod.Item::get_Damage() added by A"
        replacement = hook + " WARNING! No orig delegate, incompatible with other hooks to this method\n"
        self.assertEqual(self.counts(replacement), {})
        self.assertEqual(self.counts(replacement + hook), {})
        self.assertEqual(self.counts(hook + "\n" + hook[:-1] + "B"), {})
        for kind in ("Hook", "ILHook"):
            other = hook[:-1].replace(": Hook ", ": " + kind + " ") + "B"
            self.assertEqual(self.counts(replacement + other), {"hookConflict": 1})

    def test_empty_and_failed_logs(self):
        self.assertEqual(self.counts("  "), {"emptyLog": 1})
        counts = self.counts("[Main/WARN] [tML]: Error in ReceiveExtraAI\n"
                             "[Main/ERROR] [Terraria]: error\n[Main/FATAL] [tML]: crash\n"
                             "PatchId=Example disabled: changed target\nquarantineUntil=123\n")
        self.assertEqual(counts, {"WARN": 1, "ERROR": 1, "FATAL": 1, "extraAI": 1,
                                  "disabledPatch": 1, "packetFault": 1})

    def test_shader_coverage(self):
        shader = "Assets/AutoloadedEffects/Shaders/Example"
        screen = "Assets/AutoloadedEffects/Filters/Screen"
        entries = [shader + ".xnb", screen + ".fxc", shader + ".fx",
                   "Compiler/AutoloadedEffects/Shaders/Tool.xnb"]
        for batch in (None, ("pin", {shader: "Effect"}), ("pin", {shader: "Texture2D", screen: "Effect"})):
            with self.assertRaisesRegex(ValueError, "missing autoloaded effect"):
                verify_assets("Luminance", batch, "pin", entries)
        verify_assets("Luminance", ("pin", {shader: "Effect", screen: "Effect"}), "pin", entries)

    def test_generation(self):
        zones = "dungeon temple altar sanctuary pyramid planetarium blossom garden gathic abyss sunken crag homeward depths archmage"
        trace = "WorldGen seed=test 6400x1800\n1 begin Dungeon\n1 end Dungeon 0,1ms changed=0\n"
        trace += "".join(f"{key} [Mod] OK (1, 2)\n" for key in zones.split())
        complete = trace + "lab [Redemption] Shifted (3, 4)\n"
        self.path.write_text(complete, encoding="utf-8")
        self.assertEqual(pass_order(self.path, strict=True)[0]["zones"]["lab"], "Shifted")
        for invalid in (trace, complete.replace("Shifted", "Missing"), complete.replace("Shifted", "Repaired"),
                        complete + "Conflict: lab\n", complete + "2 begin LatePass\n",
                        complete.replace("1 end", "2 end"), complete.replace("OK", "Overlap"),
                        complete + "lab [Mod] OK (3, 4)\n", complete + "BoundsOverlap=gathic\n"):
            self.path.write_text(invalid, encoding="utf-8")
            with self.assertRaises(ValueError):
                pass_order(self.path, strict=True)


if __name__ == "__main__":
    unittest.main()
