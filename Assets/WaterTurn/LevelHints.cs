using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    internal enum MechanismKind
    {
        Sponge = 0,
        Spike = 1,
        Valve = 2,
        Portal = 3,
        ReverseButton = 4,
        TimedSensor = 5,
        Gate = 6,
        Spring = 7,
        Crate = 8,
        PressurePlate = 9,
        Membrane = 10,
        Pearl = 11,
    }

    internal readonly struct MechanismSpec
    {
        public readonly MechanismKind Kind;
        public readonly string Name;
        public readonly string Description;

        public MechanismSpec(MechanismKind kind, string name, string description)
        {
            Kind = kind;
            Name = name;
            Description = description;
        }
    }

    /// <summary>
    /// Supplies structured 2-stage hint metadata and authentic in-game mechanism icons.
    /// Stage 1 focuses on core mechanisms and concise observation targets;
    /// Stage 2 is solved dynamically from the live board via <see cref="Puzzle.SearchRoutes"/>.
    /// </summary>
    internal static class LevelHints
    {
        static Sprite pearlSprite;
        static Sprite membraneSprite;
        static Sprite sensorButtonSprite;
        static Sprite gateFrameSprite;
        static Sprite gateSlabSprite;
        static Sprite waterSprite;
        static Sprite crateFallbackSprite;
        static bool atlasLookedUp;

        static readonly string[] Stage1Focuses =
        {
            "看哪侧墙能让两水靠拢",
            "分清哪格载鱼哪格垫刺",
            "海绵可吸走多余空水",
            "空水停刺上可替鱼刹车",
            "留意右刺与出口下水道",
            "看哪格水能停在按钮上",
            "先清会误压按钮的空水",
            "看哪股水压钮时鱼过闸",
            "空水先过闸，双水卡钮",
            "留意石柱后避绵垫水位",
            "单向阀箭头朝下才通水",
            "看两门位置与石柱对齐",
            "看传送落点与出口阀向",
            "看左上按钮与出口阀向",
            "看反向按钮与两换乘点",
            "左室避绵保水再送水桥",
            "看双桥泉眼与右室海绵",
            "让水桥两侧同时靠上水",
            "看泉眼与出口左上凹位",
            "找两池水同时贴桥角度",
            "借固定泉眼接通两侧水",
            "木箱换向时可借用泉眼",
            "看海绵上方空位与挡水",
            "看能绕到箱后的共用格",
            "看箱过窄口后的绕后路",
            "看双箱离水定型挡水位",
        };

        static readonly string[] TutorialFocuses =
        {
            "观察上水与出口折角",
            "看哪格水能停在井下",
            "借泉眼等活水靠过来",
            "空水穿刺，小鱼避刺",
        };

        public static string GetStage1Focus(int levelIndex, Level level)
        {
            int tutStep = GameSession.TutorialStepOf(levelIndex);
            if (tutStep >= 0 && tutStep < TutorialFocuses.Length)
                return TutorialFocuses[tutStep];
            if (levelIndex >= 0 && levelIndex < Stage1Focuses.Length)
                return Stage1Focuses[levelIndex];
            return "先看机关与出口间阻隔";
        }

        public static List<MechanismSpec> CollectMechanisms(Level level)
        {
            var list = new List<MechanismSpec>();
            if (level == null) return list;

            bool hasGrate = level.Tiles.IndexOf('G') >= 0;
            bool hasGate = level.Tiles.IndexOf('D') >= 0 || level.HasPlateGate;
            bool hasCrate = level.Start != null && level.Start.Boxes.Length > 0;

            if (level.HasSponge)
                list.Add(new MechanismSpec(MechanismKind.Sponge, "海绵",
                    "吸干流进来的整格水。"));
            if (hasGrate)
                list.Add(new MechanismSpec(MechanismKind.Spike, "地刺",
                    "小鱼碰上地刺会失死亡。"));
            if (level.HasValve)
                list.Add(new MechanismSpec(MechanismKind.Valve, "单向阀",
                    "只放行顺着箭头方向的水。"));
            if (level.HasPortal)
                list.Add(new MechanismSpec(MechanismKind.Portal, "传送门",
                    "两门对称互通；水流进后从另一门下方流出。"));
            if (level.HasReverse)
                list.Add(new MechanismSpec(MechanismKind.ReverseButton, "反向按钮",
                    "让全场单向阀箭头翻转 180°。"));
            if (level.HasLatch)
                list.Add(new MechanismSpec(MechanismKind.TimedSensor, "时效按钮",
                    "有水压住时开启石闸门，水离开便关闭。"));
            if (hasGate)
                list.Add(new MechanismSpec(MechanismKind.Gate, "石闸门",
                    "水可直接流过；闸门关闭时小鱼经过会失败。"));
            if (level.HasSpring)
                list.Add(new MechanismSpec(MechanismKind.Spring, "泉眼",
                    "固定不动的水格，旋转房间也不会滑走。"));
            if (hasCrate)
                list.Add(new MechanismSpec(MechanismKind.Crate, "木箱",
                    "不随重力下落；箱底有水时小鱼可推动。"));
            if (level.Plates.Length > 0)
                list.Add(new MechanismSpec(MechanismKind.PressurePlate, "重压板",
                    "压住后永久开启闸门。"));
            if (level.HasMembrane)
                list.Add(new MechanismSpec(MechanismKind.Membrane, "水桥",
                    "过鱼不过水，穿过时落点须有水。"));
            if (level.Pearl >= 0)
                list.Add(new MechanismSpec(MechanismKind.Pearl, "珍珠",
                    "先游过去拾取，出口才会开启。"));

            return list;
        }

        public static List<MechanismSpec> CollectUnseenMechanisms(Level level, int seenMask, out int updatedMask)
        {
            updatedMask = seenMask;
            var all = CollectMechanisms(level);
            var unseen = new List<MechanismSpec>();
            for (int i = 0; i < all.Count; i++)
            {
                int bit = 1 << (int)all[i].Kind;
                if ((seenMask & bit) != 0) continue;
                unseen.Add(all[i]);
                updatedMask |= bit;
            }
            return unseen;
        }

        public static Sprite FishSprite()
        {
            var idle = FishArt.Idle(FishFacing.Right);
            if (idle != null && idle.Length > 0 && idle[0] != null) return idle[0];
            var swim = FishArt.Swim(FishFacing.Right);
            return swim != null && swim.Length > 0 ? swim[0] : null;
        }

        public static Sprite ExitSprite() => ExitWhirlpoolView.FirstFrame;

        static Sprite PearlSprite(LevelBoard board)
        {
            if (board != null && board.pearl != null && board.pearl.sprite != null)
                return board.pearl.sprite;
            if (pearlSprite == null)
                pearlSprite = Resources.Load<Sprite>("Art/Ground/pearl_pixel");
            return pearlSprite;
        }

        static Sprite CrateSprite(LevelBoard board)
        {
            if (board != null)
            {
                if (board.crates != null && board.crates.Length > 0 && board.crates[0] != null)
                {
                    var img = board.crates[0].GetComponent<Image>();
                    if (img != null && img.sprite != null) return img.sprite;
                }
                if (board.crate != null)
                {
                    var img = board.crate.GetComponent<Image>();
                    if (img != null && img.sprite != null) return img.sprite;
                }
            }
            if (crateFallbackSprite == null)
                crateFallbackSprite = Resources.Load<Sprite>("Art/Water/wood");
            return crateFallbackSprite;
        }

        static void EnsureAtlasSprites()
        {
            if (atlasLookedUp) return;
            atlasLookedUp = true;
            foreach (var sprite in Resources.LoadAll<Sprite>(DungeonSkinPreview.AtlasPath))
            {
                if (sprite == null) continue;
                if (sprite.name == "T17_17") gateSlabSprite = sprite;
            }
        }

        static Sprite SensorButtonSprite()
        {
            if (sensorButtonSprite == null)
                sensorButtonSprite = Resources.Load<Sprite>("Art/Ground/timed_sensor_button");
            return sensorButtonSprite;
        }

        static Sprite GateFrameSprite()
        {
            if (gateFrameSprite == null)
                gateFrameSprite = Resources.Load<Sprite>("Art/Ground/sensor_gate_frame");
            return gateFrameSprite;
        }

        static Sprite MembraneSprite()
        {
            if (membraneSprite == null)
                membraneSprite = Resources.Load<Sprite>("Art/Ground/membrane_bridge");
            return membraneSprite;
        }

        static Sprite WaterSprite()
        {
            if (waterSprite == null)
                waterSprite = Resources.Load<Sprite>("Art/Water/water_0");
            return waterSprite;
        }

        /// <summary>
        /// Builds a self-contained visual icon matching the mechanism's actual in-game art.
        /// </summary>
        public static RectTransform CreateMechanismIcon(Transform parent, MechanismKind kind, float size,
            LevelBoard board, Sprite rounded)
        {
            var root = HubUi.NewRect(parent, "Icon_" + kind, Vector2.zero, new Vector2(size, size));
            var backing = root.gameObject.AddComponent<Image>();
            backing.sprite = rounded;
            backing.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            backing.color = new Color32(10, 24, 32, 220);
            backing.raycastTarget = false;

            float inner = size * 0.78f;

            switch (kind)
            {
                case MechanismKind.Sponge:
                    AddSprite(root, SpongeArt.Dry, inner, Color.white);
                    break;

                case MechanismKind.Spike:
                    AddSprite(root, SpikeArt.Idle ?? SpikeArt.Retracted, inner, Color.white);
                    break;

                case MechanismKind.Portal:
                    AddSprite(root, WaterGame.PortalSprite, inner * 1.06f, Color.white);
                    break;

                case MechanismKind.PressurePlate:
                    AddSprite(root, WaterGame.PressurePlateArt.Released, inner, Color.white);
                    break;

                case MechanismKind.ReverseButton:
                    if (WaterGame.ReverseButtonArt.Released != null)
                        AddSprite(root, WaterGame.ReverseButtonArt.Released, inner, Color.white);
                    else
                    {
                        var dia = HubUi.NewImage(root, "Dia", Vector2.zero, Vector2.one * (inner * .72f),
                            null, new Color32(236, 116, 92, 255));
                        dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                    }
                    break;

                case MechanismKind.TimedSensor:
                    if (SensorButtonSprite() != null)
                        AddSprite(root, SensorButtonSprite(), inner, new Color32(255, 188, 112, 255));
                    else
                    {
                        var dia = HubUi.NewImage(root, "Dia", Vector2.zero, Vector2.one * (inner * .65f),
                            null, new Color32(255, 188, 112, 255));
                        dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                    }
                    break;

                case MechanismKind.Gate:
                    EnsureAtlasSprites();
                    if (GateFrameSprite() != null)
                        AddSprite(root, GateFrameSprite(), inner, new Color32(236, 214, 178, 255));
                    var slab = board != null && board.gate != null && board.gate.sprite != null
                        ? board.gate.sprite : gateSlabSprite;
                    if (slab != null)
                        AddSprite(root, slab, inner * 0.72f, Color.white);
                    else
                        HubUi.NewImage(root, "GateBar", Vector2.zero, new Vector2(inner * .72f, inner * .72f),
                            null, new Color32(255, 193, 124, 255));
                    break;

                case MechanismKind.Valve:
                    BuildValveMiniIcon(root, inner);
                    break;

                case MechanismKind.Spring:
                    if (WaterSprite() != null)
                        AddSprite(root, WaterSprite(), inner * .88f, new Color32(126, 208, 198, 240));
                    BuildSpringMiniOverlay(root, inner * .88f);
                    break;

                case MechanismKind.Crate:
                    if (CrateSprite(board) != null)
                        AddSprite(root, CrateSprite(board), inner, Color.white);
                    else
                        HubUi.NewImage(root, "Box", Vector2.zero, Vector2.one * (inner * .78f),
                            null, new Color32(174, 124, 72, 255));
                    break;

                case MechanismKind.Membrane:
                    if (MembraneSprite() != null)
                        AddSprite(root, MembraneSprite(), inner, Color.white);
                    else
                        HubUi.NewImage(root, "Membrane", Vector2.zero, Vector2.one * (inner * .82f),
                            null, new Color32(150, 240, 235, 150));
                    break;

                case MechanismKind.Pearl:
                    if (PearlSprite(board) != null)
                        AddSprite(root, PearlSprite(board), inner * .82f, Color.white);
                    else
                        HubUi.NewImage(root, "Pearl", Vector2.zero, Vector2.one * (inner * .55f),
                            null, new Color32(255, 224, 130, 255));
                    break;
            }

            return root;
        }

        public static Image AddSprite(Transform parent, Sprite sprite, float size, Color tint)
        {
            var img = HubUi.NewImage(parent, "Sprite", Vector2.zero, new Vector2(size, size), sprite, tint);
            img.preserveAspect = true;
            return img;
        }

        static void BuildValveMiniIcon(RectTransform parent, float size)
        {
            var socket = HubUi.NewImage(parent, "ValveSocket", Vector2.zero,
                Vector2.one * (size * .90f), null, WaterGame.ValveArt.SocketColor);
            var shaft = HubUi.NewRect(socket.rectTransform, "Arrow", Vector2.zero, Vector2.zero);
            shaft.localRotation = Quaternion.Euler(0, 0, 180f); // downward arrow (flow direction)
            HubUi.NewImage(shaft, "Stem", WaterGame.ValveArt.StemCenter * size,
                new Vector2(size * WaterGame.ValveArt.StemSize.x, size * WaterGame.ValveArt.StemSize.y),
                null, WaterGame.ValveArt.ArrowColor);
            var tip = HubUi.NewImage(shaft, "Tip", WaterGame.ValveArt.TipCenter * size,
                new Vector2(size * WaterGame.ValveArt.TipSize.x, size * WaterGame.ValveArt.TipSize.y),
                null, WaterGame.ValveArt.ArrowColor);
            tip.rectTransform.localRotation = Quaternion.Euler(0, 0, WaterGame.ValveArt.TipRotation);
        }

        static void BuildSpringMiniOverlay(RectTransform parent, float span)
        {
            float t = Mathf.Max(2f, span * .10f);
            var rim = new Color32(108, 218, 206, 220);
            HubUi.NewImage(parent, "Top", new Vector2(0, span * .5f), new Vector2(span, t), null, rim);
            HubUi.NewImage(parent, "Bot", new Vector2(0, -span * .5f), new Vector2(span, t), null, rim);
            HubUi.NewImage(parent, "Left", new Vector2(-span * .5f, 0), new Vector2(t, span), null, rim);
            HubUi.NewImage(parent, "Right", new Vector2(span * .5f, 0), new Vector2(t, span), null, rim);
        }
    }
}
