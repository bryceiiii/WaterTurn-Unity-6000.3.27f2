"""Parse a Unity scene/prefab YAML and dump PrefabInstance cells.

Used to hunt for stacked/overlapping board objects at one anchored position.
"""
import re
import sys
import glob
import os

GUID_NAMES = {
    "81c2883240844bd4ab56b8d33cee18f9": "Tile_Wall",
    "db5f51d9d93b46149b689a3a2806bfb6": "Tile_Floor",
    "5c4efb000c61b2242aa0a19a33cee2c6": "Effect_Water",
    "6430a8f00ab871a40bc80c8b0c8fd124": "Obstacle_Grate",
    "824bd52c8f6eb2c43a9a7eca5cdd405f": "Player_Fish",
}


def load_guid_names(root):
    """Build guid -> asset name map for prefabs referenced by the scene."""
    for meta in glob.glob(os.path.join(root, "Assets", "**", "*.prefab.meta"), recursive=True):
        try:
            with open(meta, "r", encoding="utf-8", errors="ignore") as f:
                txt = f.read()
        except OSError:
            continue
        m = re.search(r"guid:\s*([0-9a-f]{32})", txt)
        if m:
            name = os.path.basename(meta)[: -len(".prefab.meta")]
            GUID_NAMES.setdefault(m.group(1), name)


def parse(scene_path):
    with open(scene_path, "r", encoding="utf-8", errors="ignore") as f:
        text = f.read()
    docs = re.split(r"^--- !u!", text, flags=re.M)
    instances = []
    for doc in docs:
        if "PrefabInstance:" not in doc:
            continue
        src = re.search(r"m_SourcePrefab:\s*\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]{32})", doc)
        if not src:
            continue
        guid = src.group(2)
        props = {}
        name = None
        for m in re.finditer(
            r"propertyPath:\s*(\S+)\s*\n\s*value:\s*(.*?)\s*\n", doc
        ):
            props[m.group(1)] = m.group(2).strip()
        for key in ("m_AnchoredPosition.x", "m_AnchoredPosition.y", "m_LocalPosition.x",
                    "m_LocalPosition.y", "m_SortingOrder", "m_IsActive", "m_Name",
                    "m_SizeDelta.x", "m_SizeDelta.y", "m_Color.a", "m_Sprite"):
            if key in props:
                pass
        # name override
        nm = re.search(r"propertyPath:\s*m_Name\s*\n\s*value:\s*(.*)", doc)
        name = nm.group(1).strip() if nm else None
        instances.append({
            "guid": guid,
            "prefab": GUID_NAMES.get(guid, guid[:8]),
            "name": name,
            "x": float(props.get("m_AnchoredPosition.x", props.get("m_LocalPosition.x", "nan")) or "nan"),
            "y": float(props.get("m_AnchoredPosition.y", props.get("m_LocalPosition.y", "nan")) or "nan"),
            "sort": props.get("m_SortingOrder"),
            "active": props.get("m_IsActive"),
            "sprite": props.get("m_Sprite"),
            "alpha": props.get("m_Color.a"),
            "raw_props": props,
        })
    return instances


def main():
    root = sys.argv[1]
    scene = sys.argv[2]
    tx = float(sys.argv[3]) if len(sys.argv) > 3 else None
    ty = float(sys.argv[4]) if len(sys.argv) > 4 else None
    load_guid_names(root)
    insts = parse(scene)
    print(f"{os.path.basename(scene)}: {len(insts)} prefab instances")
    if tx is not None and ty is not None:
        print(f"\n=== instances near ({tx}, {ty}) ===")
        for i in insts:
            if abs(i["x"] - tx) < 0.5 and abs(i["y"] - ty) < 0.5:
                print(f"  {i['prefab']:<14} name={i['name']} pos=({i['x']},{i['y']}) "
                      f"sort={i['sort']} active={i['active']} alpha={i['alpha']} sprite={i['sprite']}")
        # neighbours
        print("\n=== neighbours (within 2 cells) ===")
        for i in insts:
            if abs(i["x"] - tx) <= 2.5 and abs(i["y"] - ty) <= 2.5:
                print(f"  {i['prefab']:<14} pos=({i['x']},{i['y']}) sort={i['sort']} active={i['active']}")
    from collections import Counter
    c = Counter((round(i["x"], 2), round(i["y"], 2)) for i in insts)
    dup = [(k, v) for k, v in c.items() if v > 1]
    print(f"\n=== cells with more than one instance: {len(dup)} ===")
    for (x, y), v in sorted(dup, key=lambda t: -t[1])[:25]:
        kinds = [i["prefab"] for i in insts if round(i["x"], 2) == x and round(i["y"], 2) == y]
        print(f"  ({x},{y}) x{v}: {kinds}")
    print("\n=== prefab counts ===")
    for k, v in Counter(i["prefab"] for i in insts).most_common():
        print(f"  {k}: {v}")


if __name__ == "__main__":
    main()
