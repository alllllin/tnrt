using System;
using Fusion;
using Applications.Battle.Network.Protocol;

namespace Applications.Battle.Network.Fusion
{
    /// <summary>
    /// Fusion 同步的最终战斗状态。
    /// 它不运行 BattleSession，只保存服务器已经计算好的结果。
    /// </summary>
    public struct BattleFusionCharacterState : INetworkStruct
    {
        public int Id;
        public int PositionX;
        public int PositionY;
        public int PositionZ;
        public int VelocityX;
        public int VelocityY;
        public int VelocityZ;
        public int FacingDirection;
        public int ActionState;
        public int BodyState;
        public int ReactionState;
        public int LifeState;
        public int AirborneHurtPhase;
        public int CurrentHealth;
        public int MaxHealth;
        public int ActionElapsedTime;
        public int HitStunRemainingSeconds;
        public int KnockbackRemainingSeconds;
        public int KnockdownRemainingSeconds;
        public int GetupRemainingSeconds;
        public int InvincibilityRemainingSeconds;
        public int SubstitutionCooldownRemainingSeconds;
        public int AirborneReactionDamage;
        public int AirborneBounceCharges;
        public int AttackIndex;
        public int AttackInstanceId;
        public int ReactionInstanceId;

        public static BattleFusionCharacterState FromSnapshot(
            BattleCharacterSnapshot snapshot)
        {
            return new BattleFusionCharacterState
            {
                Id = snapshot.Id,
                PositionX = Encode(snapshot.PositionX, 1000f),
                PositionY = Encode(snapshot.PositionY, 1000f),
                PositionZ = Encode(snapshot.PositionZ, 1000f),
                VelocityX = Encode(snapshot.VelocityX, 1000f),
                VelocityY = Encode(snapshot.VelocityY, 1000f),
                VelocityZ = Encode(snapshot.VelocityZ, 1000f),
                FacingDirection = snapshot.FacingDirection,
                ActionState = (int)snapshot.ActionState,
                BodyState = (int)snapshot.BodyState,
                ReactionState = (int)snapshot.ReactionState,
                LifeState = (int)snapshot.LifeState,
                AirborneHurtPhase = (int)snapshot.AirborneHurtPhase,
                CurrentHealth = Encode(snapshot.CurrentHealth, 100f),
                MaxHealth = Encode(snapshot.MaxHealth, 100f),
                ActionElapsedTime = Encode(snapshot.ActionElapsedTime, 1000f),
                HitStunRemainingSeconds =
                    Encode(snapshot.HitStunRemainingSeconds, 1000f),
                KnockbackRemainingSeconds =
                    Encode(snapshot.KnockbackRemainingSeconds, 1000f),
                KnockdownRemainingSeconds =
                    Encode(snapshot.KnockdownRemainingSeconds, 1000f),
                GetupRemainingSeconds =
                    Encode(snapshot.GetupRemainingSeconds, 1000f),
                InvincibilityRemainingSeconds =
                    Encode(snapshot.InvincibilityRemainingSeconds, 1000f),
                SubstitutionCooldownRemainingSeconds =
                    Encode(snapshot.SubstitutionCooldownRemainingSeconds, 1000f),
                AirborneReactionDamage =
                    Encode(snapshot.AirborneReactionDamage, 100f),
                AirborneBounceCharges = snapshot.AirborneBounceCharges,
                AttackIndex = snapshot.AttackIndex,
                AttackInstanceId = snapshot.AttackInstanceId,
                ReactionInstanceId = snapshot.ReactionInstanceId
            };
        }

        public BattleCharacterSnapshot ToSnapshot()
        {
            return new BattleCharacterSnapshot
            {
                Id = Id,
                PositionX = Decode(PositionX, 1000f),
                PositionY = Decode(PositionY, 1000f),
                PositionZ = Decode(PositionZ, 1000f),
                VelocityX = Decode(VelocityX, 1000f),
                VelocityY = Decode(VelocityY, 1000f),
                VelocityZ = Decode(VelocityZ, 1000f),
                FacingDirection = FacingDirection,
                ActionState = (Business.Battle.CharacterActionState)ActionState,
                BodyState = (Business.Battle.CharacterBodyState)BodyState,
                ReactionState = (Business.Battle.CharacterReactionState)ReactionState,
                LifeState = (Business.Battle.CharacterLifeState)LifeState,
                AirborneHurtPhase = (Business.Battle.AirborneHurtPhase)AirborneHurtPhase,
                CurrentHealth = Decode(CurrentHealth, 100f),
                MaxHealth = Decode(MaxHealth, 100f),
                ActionElapsedTime = Decode(ActionElapsedTime, 1000f),
                HitStunRemainingSeconds = Decode(HitStunRemainingSeconds, 1000f),
                KnockbackRemainingSeconds = Decode(KnockbackRemainingSeconds, 1000f),
                KnockdownRemainingSeconds = Decode(KnockdownRemainingSeconds, 1000f),
                GetupRemainingSeconds = Decode(GetupRemainingSeconds, 1000f),
                InvincibilityRemainingSeconds = Decode(InvincibilityRemainingSeconds, 1000f),
                SubstitutionCooldownRemainingSeconds =
                    Decode(SubstitutionCooldownRemainingSeconds, 1000f),
                AirborneReactionDamage = Decode(AirborneReactionDamage, 100f),
                AirborneBounceCharges = AirborneBounceCharges,
                AttackIndex = AttackIndex,
                AttackInstanceId = AttackInstanceId,
                ReactionInstanceId = ReactionInstanceId
            };
        }

        private static int Encode(float value, float scale)
        {
            return (int)System.Math.Round(value * scale);
        }

        private static float Decode(int value, float scale)
        {
            return value / scale;
        }
    }

    public class BattleFusionStateObject : NetworkBehaviour
    {
        [Networked]
        public int SimulationTick { get; set; }

        [Networked]
        public int Phase { get; set; }

        [Networked]
        public int StartTick { get; set; }

        [Networked]
        public int Outcome { get; set; }

        [Networked]
        public BattleFusionCharacterState Player { get; set; }

        [Networked]
        public BattleFusionCharacterState Opponent { get; set; }

        // 该委托只存在于服务器本地，用于把 RPC 发送者映射到权威槽位。
        private Func<PlayerRef, byte> _playerSlotResolver;
        private bool[] _clientReady;
        private bool[] _resultAcked;

        public BattleNetworkPhase NetworkPhase => (BattleNetworkPhase)Phase;

        public bool AreBothClientsReady =>
            _clientReady != null && _clientReady[0] && _clientReady[1];

        public bool AreBothResultAcksReceived =>
            _resultAcked != null && _resultAcked[0] && _resultAcked[1];

        public void ConfigureServer(Func<PlayerRef, byte> playerSlotResolver)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            _playerSlotResolver = playerSlotResolver;
            _clientReady = new bool[2];
            _resultAcked = new bool[2];
        }

        public void SetNetworkPhase(BattleNetworkPhase phase)
        {
            if (HasStateAuthority)
            {
                Phase = (int)phase;
            }
        }

        public void SetStartTick(int startTick)
        {
            if (HasStateAuthority)
            {
                StartTick = startTick;
            }
        }

        public bool IsClientReady(byte playerSlot)
        {
            return (playerSlot == 1 || playerSlot == 2)
                && _clientReady != null
                && _clientReady[playerSlot - 1];
        }

        /// <summary>
        /// 客户端完成场景和表现初始化后发送一次 Ready。
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Reliable)]
        public void RPC_ClientReady(RpcInfo info = default)
        {
            if (!HasStateAuthority || _playerSlotResolver == null || _clientReady == null)
            {
                return;
            }

            byte playerSlot = _playerSlotResolver(info.Source);
            if (playerSlot != 1 && playerSlot != 2)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BattleFusion] ClientReady 无法识别发送者：player={info.Source}");
                return;
            }

            if (NetworkPhase != BattleNetworkPhase.Preparing)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BattleFusion] ClientReady 到达时阶段不正确：phase={NetworkPhase}，slot={playerSlot}");
                return;
            }

            _clientReady[playerSlot - 1] = true;
            UnityEngine.Debug.Log(
                $"[BattleFusion] ClientReady 已记录：slot={playerSlot}，tick={info.Tick}");
        }

        /// <summary>
        /// 客户端收到 Finished 快照后自动发送一次结果确认。
        /// 确认只表示客户端已收到最终结果，不需要用户点击。
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority, Channel = RpcChannel.Reliable)]
        public void RPC_ClientResultAck(RpcInfo info = default)
        {
            if (!HasStateAuthority
                || _playerSlotResolver == null
                || _resultAcked == null)
            {
                return;
            }

            byte playerSlot = _playerSlotResolver(info.Source);
            if (playerSlot != 1 && playerSlot != 2)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BattleFusion] ResultAck 无法识别发送者：player={info.Source}");
                return;
            }

            if (NetworkPhase != BattleNetworkPhase.Finished)
            {
                UnityEngine.Debug.LogWarning(
                    $"[BattleFusion] ResultAck 到达时阶段不正确：phase={NetworkPhase}，slot={playerSlot}");
                return;
            }

            if (_resultAcked[playerSlot - 1])
            {
                return;
            }

            _resultAcked[playerSlot - 1] = true;

            UnityEngine.Debug.Log(
                $"[BattleFusion] ResultAck 已记录：slot={playerSlot}，tick={info.Tick}");
        }

        public void WriteSnapshot(BattleStateSnapshot snapshot)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            SimulationTick = snapshot.SimulationTick;
            Phase = (int)snapshot.Phase;
            StartTick = snapshot.StartTick;
            Outcome = (int)snapshot.Outcome;
            Player = BattleFusionCharacterState.FromSnapshot(snapshot.Player);
            Opponent = BattleFusionCharacterState.FromSnapshot(snapshot.Opponent);
        }

        public BattleStateSnapshot ReadSnapshot()
        {
            return new BattleStateSnapshot
            {
                SimulationTick = SimulationTick,
                Phase = (BattleNetworkPhase)Phase,
                StartTick = StartTick,
                Outcome = (Applications.Battle.BattleOutcome)Outcome,
                Player = Player.ToSnapshot(),
                Opponent = Opponent.ToSnapshot()
            };
        }
    }
}
