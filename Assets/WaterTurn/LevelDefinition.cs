using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// The puzzle definition that used to come from <see cref="Campaign.Levels"/>.
    /// One component per level scene: <see cref="rows"/> is the authoritative
    /// ASCII board, and the prefab instances under the scene's board are its
    /// visual projection.
    /// </summary>
    public sealed class LevelDefinition : MonoBehaviour
    {
        [Tooltip("Index into Campaign.Levels (0-based). Also used to work out the next level.")]
        public int levelIndex;

        [Tooltip("Display name shown in the HUD headline.")]
        public string levelName = "Level";

        [Tooltip("Hint shown in the HUD instructions panel.")]
        [TextArea(2, 4)]
        public string hint = "";

        [Tooltip("ASCII board, one string per row.  # wall   . floor   ~ water   P player   B wet crate   C dry crate   X heavy plate   x heavy plate that accepts a crate after a sponge absorbs water   U/R/V/L directional portal pair 0 (Up/Right/Down/Left; legacy 1/2 defaults Down)   5/6/7/8 directional portal pair 1 (legacy 3/4)   ^ > v < one-way valve (when water flows through, it is jetted to the first dry crate downstream — the conduit rule)   r reverse button (any water resting on it flips every valve 180°)   s timed sensor   G grate   D gate   H heavy-plate gate (only controlled by X/x)   S sensor   K pearl   E exit   M water bridge (fish passes, water does not; landing must contain water)   o spring (always wet, never slides)   d inverted gate (open by default, closes while the sensor is wet)   A sponge (drinks the water that slides into it; a fish riding that water is lost)")]
        public string[] rows = new string[0];

        public Level ToLevel() => new Level(levelName, hint, rows);
    }
}
