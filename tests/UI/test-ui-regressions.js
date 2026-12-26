const fs = require("fs");
const path = require("path");
const assert = require("assert");

const root = path.resolve(__dirname, "../..");
const indexPath = path.join(root, "UI/src/index.js");
const modJsonPath = path.join(root, "UI/mod.json");

const src = fs.readFileSync(indexPath, "utf8");
const mod = JSON.parse(fs.readFileSync(modJsonPath, "utf8"));

assert.strictEqual(mod.id, "BetterFPS", "mod.json id must be BetterFPS");
assert.ok(src.includes('const GROUP = "bfps";'), "UI binding group must be bfps");
assert.ok(src.includes('moduleRegistry.append("GameTopRight"'), "Must register launcher in GameTopRight");
assert.ok(src.includes('moduleRegistry.append("Game"'), "Must register dashboard in Game");
assert.ok(src.includes("export default register;"), "Must export default register");
assert.ok(!src.includes("gap:"), "Avoid CSS gap for Coherent compatibility");

const expectedTriggers = [
  "togglePanel",
  "toggleProfiler",
  "resetProfiler",
  "applyPreset",
  "toggleGovernor",
  "toggleMasterEnable",
  "exportReport",
  "applyRecommendedDlss",
  "applyHq100Fps",
  "apply100FpsTurbo"
];
assert.ok(src.includes("Target100Fps"), "Must expose Target100Fps preset button");
assert.ok(src.includes("HighQuality100Fps"), "Must expose HighQuality100Fps preset button");

for (const trig of expectedTriggers) {
  assert.ok(src.includes(`"${trig}"`), `Missing trigger binding call: ${trig}`);
}

console.log("UI regression checks PASSED.");
