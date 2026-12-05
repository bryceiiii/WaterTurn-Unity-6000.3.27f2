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
        InvertedGate = 11,
        FixedSensor = 12,
        Pearl = 13,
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
    /// Supplies structured 3-stage hint metadata and authentic in-game mechanism icons.
    /// Stage 1 focuses on core mechanisms and observation targets;
    /// Stage 2 states the intermediate objective derived from Campaign / LevelDefinition hints;
    /// Stage 3 is solved dynamically from the live board via <see cref="Puzzle.SearchRoutes"/>.
    /// </summary>
    internal static class LevelHints
    {
        static Sprite exitSprite;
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
            "两格水之间隔着干地。观察哪一侧的墙能让它们靠在一起。",
            "先分辨两格水的分工：哪格用来载鱼，哪格用来垫刺。",
            "海绵不只危险，也能一口气吸走顺流撞来的多余空水。",
            "空水停在地刺上不会消失，反而能替身后的小鱼刹住车。",
            "先看中间三连地刺与顶棚海绵，思考空水怎样替鱼垫位。",
            "隔墙将水室分成两侧：观察左室时效按钮与右室石闸门。",
            "空水可以先穿过关闭的石闸，但小鱼不行；先看该换到哪格水。",
            "留意海绵和时效按钮：多余的水反而会挡住换乘路线。",
            "先数清楚哪几股空水会误压按钮，再看海绵能清理哪几股。",
            "两条滑道都能碰到按钮，留意哪一股水压住时小鱼刚好过闸。",
            "观察单向阀箭头的朝向：水永远向下落，箭头朝下才通水。",
            "观察两扇传送门的相对位置，以及中间石柱和出口的对齐关系。",
            "同时留意传送门的落点，以及出口上方单向阀的通行朝向。",
            "先看左上角反向按钮与出口阀的朝向，合理分配三格水。",
            "出口被单向阀封住，留意反向按钮位置与两处换乘落脚点。",
            "泉眼是固定不动的水格，观察它如何把两侧水流接起来。",
            "活水会从箱底流走，泉眼不会。留意木箱换向时能借哪一格泉眼。",
            "观察右侧的两只箱子。每向前推一格，下一次推动需要的站位也会变。",
            "先数一数能绕到木箱另一侧的路。哪几格会同时影响两只箱子？",
            "左侧窄道和右侧回廊的换向空间不同。观察箱子经过窄口后还能从哪里绕到它背后。",
            "水桥过鱼不过水，观察怎样让水桥两侧同时靠上水。",
            "留意泉眼落脚点，以及出口左上方能卡住水格的凹位。",
            "观察两池活水在不同朝向下的停点，找准两侧同时贴桥的角度。",
            "凹槽里的时效按钮需要留水守住，留意出口旁空位的卡位作用。",
            "留意双水桥间的泉眼、海绵，以及逆闸在感应格有水时合上的规则。",
            "先理清木箱、时效按钮、地刺、单向阀与珍珠之间的先后顺序。",
        };

        static readonly string[] Stage2Goals =
        {
            "先转动房间让两格水靠拢，游到另一格水，再转动，让载鱼的水流向出口。",
            "避开海绵保住两格水，用另一格水护着小鱼越过地刺抵达出口。",
            "先借地刺把下方空水顶上搭桥，游到下侧后再把多余空水送进海绵。",
            "先换位到空水身后，借地刺停在双海绵间，再清掉多余空水去出口。",
            "借三连地刺倒腾空水垫住小鱼，喂海绵清掉顶层多余水后隔刺铺桥。",
            "让左室的水压住时效按钮开闸，同时带右室的小鱼穿过打开的闸门。",
            "先让右室空水在出口附近铺好位，再趁左室水压住按钮开闸时带鱼通过。",
            "先用海绵吸走多余的水腾出换乘位，趁水压住按钮时转动带鱼过闸。",
            "先把会误压按钮的空水送进海绵，只留合适的一股去压按钮开闸。",
            "先让海绵吸掉用不上的那股空水，让正确的水在合适时机压住按钮。",
            "转动房间直到阀门箭头朝下，让载鱼的水顺着箭头流向出口。",
            "先换到下方水格，经左上门将两格水送到右上，再借石柱对准出口下落。",
            "先借传送门把水送进右侧隔间，再将房间转到阀门朝下的角度过关。",
            "先将一格水经传送门送到反向按钮翻转阀门，再带小鱼穿阀到出口。",
            "借助传送门与换乘先把空水压上反向按钮，再送小鱼穿过翻转后的出口阀。",
            "先让水靠上泉眼并游上去站稳，再转动房间等另一侧的水靠过来换乘。",
            "把木箱横推到泉眼，再绕到上方把木箱推上重压板。",
            "如果就近推箱会失去下一次的站位，先找一格能从两面接近的泉眼临时停箱。",
            "试着给挡路的木箱找一个临时停位。压板触发后，闸门会保持开启。",
            "先找出上下两层共用的站位。为一只箱子选停位时，也要给下一只箱子留出换向空间。",
            "转动房间让水桥两侧都有水，游过水桥换到另一池水中再前往出口。",
            "利用出口左上空位替对岸水刹住车停在水桥边，再从泉眼游过水桥。",
            "先把两池水都送到水桥两侧完成换乘，再借对岸的水抵达出口。",
            "先安排一格水留在按钮处开闸，另一格水停到水桥对面来接应小鱼。",
            "先借接应水穿桥换乘，完成任务后把压着感应格的水喂给海绵重开逆闸。",
            "先推木箱改水路并留水压住按钮，避开地刺顺阀过闸，取珍珠再回出口。",
        };

        static readonly string[] TutorialFocuses =
        {
            "小鱼只能在水里游动。先观察上方相邻的水格。",
            "留意左上角的地刺与左下角的海绵：空水可停在地刺上，海绵会把流进去的水吸干。",
            "隔墙将水室分成左右两侧：先看左室时效按钮与右室石闸门的位置关系。",
            "先看左上角传送门的配对去向，再留意下层出口前单向阀箭头的朝向。",
            "先看木箱右侧的泉眼与下方重压板：活水会随旋转流走，泉眼上的水不会。",
        };

        static readonly string[] TutorialGoals =
        {
            "先游到上方的水格，再转动房间让水载着小鱼流向出口。",
            "顺时针转动把空水送到左上角地刺垫位，避开左下角海绵后带鱼靠上去并落入出口。",
            "逆时针转动把左室空水送到时效按钮开闸，同时保持水压住按钮并带右室小鱼过闸。",
            "向右转进传送门落到下层单向阀前，再转动房间让箭头朝向屏幕下方穿过阀门。",
            "先把湿木箱推上泉眼保水，绕到箱子上方将其推入重压板开闸，再游回活水抵达出口。",
        };

        public static string GetStage1Focus(int levelIndex, Level level)
        {
            int tutStep = GameSession.TutorialStepOf(levelIndex);
            if (tutStep >= 0 && tutStep < TutorialFocuses.Length)
                return TutorialFocuses[tutStep];
            if (levelIndex >= 0 && levelIndex < Stage1Focuses.Length)
                return Stage1Focuses[levelIndex];
            return "先观察盘面上的机关图标，确认小鱼与出口之间的关键阻隔。";
        }

        public static string GetStage2Goal(int levelIndex, Level level)
        {
            int tutStep = GameSession.TutorialStepOf(levelIndex);
            if (tutStep >= 0 && tutStep < TutorialGoals.Length)
                return TutorialGoals[tutStep];
            if (levelIndex >= 0 && levelIndex < Stage2Goals.Length)
                return Stage2Goals[levelIndex];
            if (level != null && !string.IsNullOrWhiteSpace(level.Hint))
                return level.Hint;
            return "先打通通往出口的水路，再带小鱼安全抵达出口。";
        }

        public static List<MechanismSpec> CollectMechanisms(Level level)
        {
            var list = new List<MechanismSpec>();
            if (level == null) return list;

            bool hasGrate = level.Tiles.IndexOf('G') >= 0;
            bool hasGate = level.Tiles.IndexOf('D') >= 0 || level.HasPlateGate;
            bool hasDryCrate = level.Tiles.IndexOf('C') >= 0;
            bool hasCrate = level.Start != null && level.Start.Boxes.Length > 0;

            if (level.HasSponge)
                list.Add(new MechanismSpec(MechanismKind.Sponge, "海绵",
                    "吸干流进来的整格水；小鱼骑在上面也会一起被吸走。"));
            if (hasGrate)
                list.Add(new MechanismSpec(MechanismKind.Spike, "地刺",
                    "空水可停留挡刺，小鱼碰上会失败。"));
            if (level.HasValve)
                list.Add(new MechanismSpec(MechanismKind.Valve, "单向阀",
                    hasDryCrate
                        ? "只放行顺箭头的水与鱼；顺箭头入阀的水会输到下游干箱底。"
                        : "只放行顺着箭头方向的水与小鱼。"));
            if (level.HasPortal)
                list.Add(new MechanismSpec(MechanismKind.Portal, "传送门",
                    "两门对称互通；水流进后从另一门下方流出，被挡先右后左溢出。"));
            if (level.HasReverse)
                list.Add(new MechanismSpec(MechanismKind.ReverseButton, "反向按钮",
                    "有水停在上面时，全场单向阀箭头翻转 180°。"));
            if (level.HasLatch)
                list.Add(new MechanismSpec(MechanismKind.TimedSensor, "时效按钮",
                    "有水压住时开启石闸门，水离开便关闭。"));
            if (level.Sensor >= 0)
                list.Add(new MechanismSpec(MechanismKind.FixedSensor, "感应格",
                    level.HasInvertedGate
                        ? "有水压住时，逆闸会合上挡住水流。"
                        : "进水后开启对应闸门。"));
            if (hasGate)
                list.Add(new MechanismSpec(MechanismKind.Gate, "石闸门",
                    "水可直接流过；闸门关闭时小鱼经过会失败。"));
            if (level.HasInvertedGate)
                list.Add(new MechanismSpec(MechanismKind.InvertedGate, "逆闸",
                    "默认常开；感应格有水时关上挡水。"));
            if (level.HasSpring)
                list.Add(new MechanismSpec(MechanismKind.Spring, "泉眼",
                    "固定不动的水格，旋转房间也不会滑走。"));
            if (hasCrate)
                list.Add(new MechanismSpec(MechanismKind.Crate, "木箱",
                    "不随重力下落；箱底有水时小鱼可推动。"));
            if (level.Plates.Length > 0)
                list.Add(new MechanismSpec(MechanismKind.PressurePlate, "重压板",
                    "只认木箱，全部压住后永久开启闸门。"));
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

        public static Sprite ExitSprite()
        {
            if (exitSprite == null)
                exitSprite = Resources.Load<Sprite>("Art/Exit/exit_1")
                    ?? Resources.Load<Sprite>("Art/Ground/exit_marked")
                    ?? Resources.Load<Sprite>("Art/Ground/exit_rounded");
            return exitSprite;
        }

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

                case MechanismKind.FixedSensor:
                    if (SensorButtonSprite() != null)
                        AddSprite(root, SensorButtonSprite(), inner, new Color32(226, 178, 126, 255));
                    else
                    {
                        var dia = HubUi.NewImage(root, "Dia", Vector2.zero, Vector2.one * (inner * .65f),
                            null, new Color32(226, 178, 126, 255));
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

                case MechanismKind.InvertedGate:
                    if (GateFrameSprite() != null)
                        AddSprite(root, GateFrameSprite(), inner, new Color32(96, 214, 208, 245));
                    HubUi.NewImage(root, "InvSlab", Vector2.zero, Vector2.one * (inner * .56f),
                        null, new Color32(120, 239, 234, 64));
                    break;

                case MechanismKind.Valve:
                    BuildValveMiniIcon(root, inner);
                    break;

                case MechanismKind.Spring:
                    if (WaterSprite() != null)
                        AddSprite(root, WaterSprite(), inner * .88f, new Color(.88f, .98f, .99f, .95f));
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
            var rim = new Color32(96, 214, 208, 235);
            HubUi.NewImage(parent, "Top", new Vector2(0, span * .5f), new Vector2(span, t), null, rim);
            HubUi.NewImage(parent, "Bot", new Vector2(0, -span * .5f), new Vector2(span, t), null, rim);
            HubUi.NewImage(parent, "Left", new Vector2(-span * .5f, 0), new Vector2(t, span), null, rim);
            HubUi.NewImage(parent, "Right", new Vector2(span * .5f, 0), new Vector2(t, span), null, rim);
            var eye = HubUi.NewImage(parent, "Eye", Vector2.zero, Vector2.one * (span * .28f),
                null, new Color32(186, 250, 246, 240));
            eye.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
        }
    }
}
