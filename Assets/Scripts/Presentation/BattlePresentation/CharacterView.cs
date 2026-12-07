using System;
using UnityEngine;
using Business.Battle;

namespace Presentation.BattlePresentation
{
    /// <summary>
    /// 角色表现视图 - 纯表现层
    /// 职责：读取战斗状态，同步视觉位置、动画等表现
    /// 规则：只能读取状态，绝对不能修改任何逻辑数据
    /// </summary>
    public class CharacterView : MonoBehaviour
    {
        [Header("Visual References")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private CharacterAnimationDefinition _animationDefinition;

        private int _idleStateHash;
        private int _runStateHash;
        private int _knockdownStateHash;
        private int _getupStateHash;
        private int[] _attackStateHashes = Array.Empty<int>();
        private int[] _groundHurtStateHashes = Array.Empty<int>();
        private int[] _airborneHurtStateHashes = Array.Empty<int>();
        
        // 绑定的战斗状态 - 唯一数据源
        private IBattleStateView _boundState;

        private CharacterActionState _lastActionState;
        private CharacterLifeState _lastLifeState;
        private CharacterReactionState _lastReactionState;
        private CharacterBodyState _lastBodyState;
        private AirborneHurtPhase _lastAirborneHurtPhase;
        private int _lastAttackIndex = -1;
        private int _lastReactionInstanceId = -1;
        private int _groundHurtVariantIndex = -1;
        //这个是？
        private bool _hasVisualState;

        // 无敌期间降低透明度，结束后恢复角色原本的颜色。
        private const float InvincibleAlphaMultiplier = 0.5f;

        private Color _originalSpriteColor;
        private bool _hasOriginalSpriteColor;
        private bool _hasInvincibilityVisualState;
        private bool _lastInvincibleVisualState;

       
        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (spriteRenderer == null && animator != null)
            {
                spriteRenderer = animator.GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (spriteRenderer != null)
            {
                _originalSpriteColor = spriteRenderer.color;
                _hasOriginalSpriteColor = true;
            }
        }
        private int GetStateHash(IBattleStateView state)
        {
            if (_animationDefinition == null)
            {
                return 0;
            }

            // 死亡角色不再起身；地面死亡沿用现有倒地动画。
            if (state.LifeState == CharacterLifeState.Dead
                && state.BodyState == CharacterBodyState.Grounded)
            {
                return _knockdownStateHash;
            }

            // 倒地虽然处于 Grounded，但不能回退到 Idle 表现。
            if (state.ReactionState == CharacterReactionState.Knockdown)
            {
                return _knockdownStateHash;
            }

            if (state.ReactionState == CharacterReactionState.Getup)
            {
                return _getupStateHash;
            }

            if (state.ReactionState == CharacterReactionState.Hurt)
            {
                if (state.BodyState == CharacterBodyState.Grounded
                    && _groundHurtVariantIndex >= 0
                    && _groundHurtVariantIndex < _groundHurtStateHashes.Length)
                {
                    return _groundHurtStateHashes[_groundHurtVariantIndex];
                }

                if (state.BodyState == CharacterBodyState.Airborne)
                {
                    int airborneStateHash = GetAirborneHurtStateHash(
                        state.CurrentAirborneHurtPhase);

                    if (airborneStateHash != 0)
                    {
                        return airborneStateHash;
                    }
                }

                return _idleStateHash;
            }

            switch (state.ActionState)
            {
                case CharacterActionState.Idle:
                    return _idleStateHash;

                case CharacterActionState.Run:
                    return _runStateHash;

                case CharacterActionState.Attack:
                    if (state.AttackIndex >= 0 && state.AttackIndex < _attackStateHashes.Length)
                    {
                        return _attackStateHashes[state.AttackIndex];
                    }
                    return _idleStateHash;

                default:
                    return _idleStateHash;
            }
        }

        private int GetAirborneHurtStateHash(AirborneHurtPhase phase)
        {
            int index;

            switch (phase)
            {
                case AirborneHurtPhase.Jifei0:
                    index = 0;
                    break;

                case AirborneHurtPhase.Jifei1:
                    index = 1;
                    break;

                case AirborneHurtPhase.Jifei2:
                    index = 2;
                    break;

                case AirborneHurtPhase.Jifei3:
                    index = 3;
                    break;

                default:
                    return 0;
            }

            if (index >= _airborneHurtStateHashes.Length)
            {
                return 0;
            }

            return _airborneHurtStateHashes[index];
        }

        private void UpdateActionAnimation()
        {
            if (animator == null
                || _boundState == null
                || _animationDefinition == null)
            {
                return;
            }

            bool actionChanged = !_hasVisualState || _lastActionState != _boundState.ActionState;
            bool lifeChanged = !_hasVisualState || _lastLifeState != _boundState.LifeState;

            bool attackChanged = _lastAttackIndex != _boundState.AttackIndex;
            bool reactionChanged = !_hasVisualState
                || _lastReactionInstanceId != _boundState.ReactionInstanceId;

            bool reactionStateChanged = !_hasVisualState
                || _lastReactionState != _boundState.ReactionState;

            bool bodyStateChanged = !_hasVisualState
                || _lastBodyState != _boundState.BodyState;

            bool airborneHurtPhaseChanged = !_hasVisualState
                || _lastAirborneHurtPhase
                    != _boundState.CurrentAirborneHurtPhase;

            // 角色自身攻击时，BodyState 可能会因攻击位移曲线变化。
            // 这种变化只更新空间状态，不能重置当前攻击动画的播放进度。
            bool shouldPlayAnimation = actionChanged
                || lifeChanged
                || attackChanged
                || reactionChanged
                || reactionStateChanged;

            // 受击状态的 Grounded/Airborne 切换需要切换对应的受击表现。
            if (_boundState.ReactionState == CharacterReactionState.Hurt
                && (bodyStateChanged || airborneHurtPhaseChanged))
            {
                shouldPlayAnimation = true;
            }

            if (!shouldPlayAnimation)
            {
                return;
            }

            if (_boundState.ReactionState == CharacterReactionState.Hurt
                && _boundState.BodyState == CharacterBodyState.Grounded
                && (reactionChanged || reactionStateChanged || bodyStateChanged))
            {
                SelectGroundHurtVariant();
            }

            int stateHash = GetStateHash(_boundState);

            if (stateHash == 0)
            {
                return;
            }

            animator.Play(stateHash, 0, 0f);

            _lastActionState = _boundState.ActionState;
            _lastLifeState = _boundState.LifeState;
            _lastReactionState = _boundState.ReactionState;
            _lastAttackIndex = _boundState.AttackIndex;
            _lastReactionInstanceId = _boundState.ReactionInstanceId;
            _lastBodyState = _boundState.BodyState;
            _lastAirborneHurtPhase =
                _boundState.CurrentAirborneHurtPhase;
            _hasVisualState = true;
        }

        private void SelectGroundHurtVariant()
        {
            if (_groundHurtStateHashes.Length == 0)
            {
                _groundHurtVariantIndex = -1;
                return;
            }

            int nextIndex = UnityEngine.Random.Range(0, _groundHurtStateHashes.Length);
            //直接取随机数不就行了吗？为什么还要加一并且取模？不需要确保每一次的动画都不同，所以我把下面去重删了。
            _groundHurtVariantIndex = nextIndex;
        }
        /// <summary>
        /// 绑定状态实例 - 由场景控制器统一调用
        /// </summary>
        public void BindState(
            IBattleStateView state,
            CharacterAnimationDefinition animationDefinition)
        {
            _boundState = state;
            _animationDefinition = animationDefinition;

            _hasVisualState = false;
            _lastLifeState = CharacterLifeState.Alive;
            _lastReactionState = CharacterReactionState.None;
            _lastBodyState = CharacterBodyState.Grounded;
            _lastAirborneHurtPhase = AirborneHurtPhase.None;
            _lastAttackIndex = -1;
            _lastReactionInstanceId = -1;
            _groundHurtVariantIndex = -1;
            _hasInvincibilityVisualState = false;
            _lastInvincibleVisualState = false;

            if (_hasOriginalSpriteColor && spriteRenderer != null)
            {
                spriteRenderer.color = _originalSpriteColor;
            }

            if (_animationDefinition == null)
            {
                Debug.LogError("[CharacterView] CharacterAnimationDefinition 为空");
                return;
            }

            _idleStateHash = Animator.StringToHash(
                _animationDefinition.IdleStateName);
            _runStateHash = Animator.StringToHash(
                _animationDefinition.RunStateName);
            _knockdownStateHash = Animator.StringToHash(
                _animationDefinition.KnockdownStateName);
            _getupStateHash = Animator.StringToHash(
                _animationDefinition.GetupStateName);

            _groundHurtStateHashes = BuildStateHashes(
                _animationDefinition.GroundHurtStateNames);
            _airborneHurtStateHashes = BuildStateHashes(
                _animationDefinition.AirborneHurtStateNames);
            _attackStateHashes = BuildStateHashes(
                _animationDefinition.AttackStateNames);

            ValidateAnimatorStates();
        }

        private static int[] BuildStateHashes(string[] stateNames)
        {
            if (stateNames == null)
            {
                return Array.Empty<int>();
            }

            int[] stateHashes = new int[stateNames.Length];

            for (int i = 0; i < stateNames.Length; i++)
            {
                stateHashes[i] = string.IsNullOrWhiteSpace(stateNames[i])
                    ? 0
                    : Animator.StringToHash(stateNames[i]);
            }

            return stateHashes;
        }

        // 在战斗开始时发现配置名称和 Animator Controller 不一致的问题。
        private void ValidateAnimatorStates()
        {
            if (animator == null)
            {
                Debug.LogError("[CharacterView] Animator 未绑定");
                return;
            }

            if (!HasAnimatorState(_idleStateHash))
            {
                Debug.LogError(
                    $"[CharacterView] Animator 中不存在状态: {_animationDefinition.IdleStateName}");
            }

            if (!HasAnimatorState(_runStateHash))
            {
                Debug.LogError(
                    $"[CharacterView] Animator 中不存在状态: {_animationDefinition.RunStateName}");
            }

            if (!HasAnimatorState(_knockdownStateHash))
            {
                Debug.LogError(
                    $"[CharacterView] Animator 中不存在倒地状态: {_animationDefinition.KnockdownStateName}");
            }

            if (!HasAnimatorState(_getupStateHash))
            {
                Debug.LogError(
                    $"[CharacterView] Animator 中不存在起身状态: {_animationDefinition.GetupStateName}");
            }

            for (int i = 0; i < _attackStateHashes.Length; i++)
            {
                int stateHash = _attackStateHashes[i];

                if (stateHash == 0 || !HasAnimatorState(stateHash))
                {
                    string stateName = _animationDefinition.AttackStateNames[i];

                    Debug.LogError(
                        $"[CharacterView] Animator 中不存在攻击状态: {stateName}");
                }
            }

            for (int i = 0; i < _groundHurtStateHashes.Length; i++)
            {
                int stateHash = _groundHurtStateHashes[i];

                if (stateHash == 0 || !HasAnimatorState(stateHash))
                {
                    string stateName =
                        _animationDefinition.GroundHurtStateNames[i];
                    Debug.LogError(
                        $"[CharacterView] Animator 中不存在地面受击状态 {stateName}");
                }
            }

            for (int i = 0; i < _airborneHurtStateHashes.Length; i++)
            {
                int stateHash = _airborneHurtStateHashes[i];

                if (stateHash == 0 || !HasAnimatorState(stateHash))
                {
                    string stateName =
                        _animationDefinition.AirborneHurtStateNames[i];
                    Debug.LogError(
                        $"[CharacterView] Animator 中不存在击飞状态: {stateName}");
                }
            }
        }

        private bool HasAnimatorState(int stateHash)
        {
            return stateHash != 0 && animator.HasState(0, stateHash);
        }


        private void Update()
        {
            if (_boundState == null)
            {
                return;
            }
            
            UpdateActionAnimation();
            UpdateInvincibilityVisual();

            if (spriteRenderer != null)
            {
                // FacingDirection: 1 = right, -1 = left
                spriteRenderer.flipX = _boundState.FacingDirection < 0;
            }
        }
        /// <summary>
        /// 由 BattleSceneController 使用统一的渲染采样点刷新角色位置。
        /// </summary>
        public void RenderPosition(Vector3 renderPosition)
        {
            // 同步逻辑位置到视觉节点
            transform.position = renderPosition;

            // ===== 扩展点：后续状态→动画映射、特效播放都在这里 =====
        }

        private void UpdateInvincibilityVisual()
        {
            if (_boundState == null
                || spriteRenderer == null
                || !_hasOriginalSpriteColor)
            {
                return;
            }

            bool isInvincible = _boundState.InvincibilityRemainingSeconds > 0f;

            if (_hasInvincibilityVisualState
                && _lastInvincibleVisualState == isInvincible)
            {
                return;
            }

            Color targetColor = _originalSpriteColor;

            if (isInvincible)
            {
                targetColor.a = _originalSpriteColor.a * InvincibleAlphaMultiplier;
            }

            spriteRenderer.color = targetColor;
            _lastInvincibleVisualState = isInvincible;
            _hasInvincibilityVisualState = true;
        }

        private void OnDisable()
        {
            if (spriteRenderer != null && _hasOriginalSpriteColor)
            {
                spriteRenderer.color = _originalSpriteColor;
            }

            _hasInvincibilityVisualState = false;
        }
    }
}
