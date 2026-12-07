using Business.Battle;

namespace Presentation.BattlePresentation.Composition
{
    /// <summary>
    /// 当前阶段用于组装测试角色配置。
    ///
    /// 它只负责提供静态攻击数据，不参与攻击运行时逻辑。
    /// 后续接入正式配置系统后，可以由配置管理模块替代。
    /// </summary>
    public static class TemporaryCharacterDefinitionFactory
    {
        public static CharacterDefinition CreateZuoZhu()
        {
            return new CharacterDefinition
            {
                CharacterId = "zuozhu",
                Attacks = new[]
                {
                    CreateAttack1(),
                    CreateAttack2(),
                    CreateAttack3(),
                    CreateAttack4(),
                    CreateAttack5()
                }
            };
        }
        private const float AttackFrameRate = 25f;

        /// <summary>
        /// 将动画帧号转换为该帧开始时对应的逻辑时间。
        /// 第 1 帧从 0 秒开始，因此第 N 帧对应 (N - 1) / 25 秒。
        /// </summary>
        private static float FrameTime(int frame)
        {
            return (frame - 1) / AttackFrameRate;
        }
        private static AttackDefinition CreateAttack1()
        {
            return new AttackDefinition
            {
                DurationSeconds = 9f / 25f,

                // 1A：第 6~9 帧允许接下一段。
                ComboWindowStartSeconds = 5f / 25f,
                ComboWindowEndSeconds = 9f / 25f,
                //移动距离为1正好。
                MotionKeys = new[]
                {
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(1),
                        OffsetX = 0f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(5),
                        OffsetX = 1f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(9),
                        OffsetX = 1f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    }
                }
            };
        }

        private static AttackDefinition CreateAttack2()
        {
            return new AttackDefinition
            {
                DurationSeconds = 31f / 25f,

                // 2A：第 16~18 帧允许接下一段。
                ComboWindowStartSeconds = 15f / 25f,
                ComboWindowEndSeconds = 18f / 25f,
                //是向前先跃起踢一脚，然后原地转身踢第二脚，所以只有前几帧有位移。
                MotionKeys = new[]
                {
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(1),
                        OffsetX = 0f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(5),
                        OffsetX = 1.5f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(31),
                        OffsetX = 1.5f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    }
                }
            };
        }

        private static AttackDefinition CreateAttack3()
        {
            return new AttackDefinition
            {
                DurationSeconds = 31f / 25f,

                // 3A：第 12~20 帧允许接下一段。
                ComboWindowStartSeconds = 11f / 25f,
                ComboWindowEndSeconds = 20f / 25f,
                // 2A会把人踢飞，所以3A要向前冲一段距离加上一肘击
                MotionKeys = new[]
                {
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(1),
                        OffsetX = 0f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(3),
                        OffsetX = 0.2f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(5),
                        OffsetX = 0.5f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(8),
                        OffsetX = 3f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(31),
                        OffsetX = 3f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    }
                }
            };
        }

        private static AttackDefinition CreateAttack4()
        {
            return new AttackDefinition
            {
                DurationSeconds = 30f / 25f,

                // 4A：第 9~11 帧允许接下一段。
                ComboWindowStartSeconds = 8f / 25f,
                ComboWindowEndSeconds = 11f / 25f,
                // 4A 包含前冲、上升和落地过程。
                //前冲速度很快，直接做一个类似瞬移的感觉了。不知道我这样设置是否能做出来1到3帧是蓄力，第四帧瞬间到目标位置，后续缓慢上升，然后再正常下落。
                //然后后续就是模拟下落
                //本来应该是曲线，这里用几段直线模拟，如果看起来没问题就好。
                MotionKeys = new[]
                {
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(1),
                        OffsetX = 0f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(3),
                        OffsetX = 0.20f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {   
                        TimeSeconds = FrameTime(4),
                        OffsetX = 5f,
                        OffsetY = 4.5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(5),
                        OffsetX = 5f,
                        OffsetY = 4.75f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(8),
                        OffsetX = 5f,
                        OffsetY = 5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(10),
                        OffsetX = 5f,
                        OffsetY = 5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(12),
                        OffsetX = 5.5f,
                        OffsetY = 4.5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(14),
                        OffsetX = 6f,
                        OffsetY = 3.5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(20),
                        OffsetX = 7f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(30),
                        OffsetX = 7f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    }

                }
            };
        }

        private static AttackDefinition CreateAttack5()
        {
            return new AttackDefinition
            {
                DurationSeconds = 68f / 25f,

                // 5A 是最后一段，不存在下一段连招窗口。
                ComboWindowStartSeconds = 0f,
                ComboWindowEndSeconds = 0f,
                 // 5A 的两个伤害窗口暂时只记录在文档中，
                // 当前这里只配置攻击位移，不实现伤害判定。
                //5A本身是快速下砸之后向前快速劈砍，之后原地耍帅后摇，所以我加了很多位移，为了让表现合理。
                //值得一提的是，5A开始的瞬间有一个向角色前方的瞬移。
                MotionKeys = new[]
                {
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(1),
                        OffsetX = 5f,
                        OffsetY = 0f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(3),
                        OffsetX = 5f,
                        OffsetY = -2.5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(8),
                        OffsetX = 5f,
                        OffsetY = -5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(10),
                        OffsetX = 8f,
                        OffsetY = -5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(11),
                        OffsetX = 15f,
                        OffsetY = -5f,
                        OffsetZ = 0f
                    },
                    new AttackMotionKey
                    {
                        TimeSeconds = FrameTime(68),
                        OffsetX = 15f,
                        OffsetY = -5f,
                        OffsetZ = 0f
                    }
                }
            };
        }
    }
}