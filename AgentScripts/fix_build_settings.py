import os, re

root = r"D:/UnityProjects/WaterTurn-Unity-6000.3.27f2"
scenes = os.path.join(root, "Assets", "Scenes")
NL = chr(10)

order = ["WaterTurnHub"] + ["Level_%02d" % i for i in range(1, 27)]
lines = ["%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!1045 &1", "EditorBuildSettings:",
         "  m_ObjectHideFlags: 0", "  serializedVersion: 2", "  m_Scenes:"]
for name in order:
    meta = os.path.join(scenes, name + ".unity.meta")
    txt = open(meta, encoding="utf-8").read()
    guid = re.search(r"guid: ([0-9a-f]{32})", txt).group(1)
    lines += ["  - enabled: 1", "    path: Assets/Scenes/%s.unity" % name, "    guid: " + guid]
lines += ["  m_configObjects: {}", "  m_UseUCBPForAssetBundles: 0", ""]
open(os.path.join(root, "ProjectSettings", "EditorBuildSettings.asset"), "w", encoding="utf-8", newline=chr(10)).write(NL.join(lines))
print("written", len(order), "scenes")
print([l for l in lines if "path:" in l][8:14])
