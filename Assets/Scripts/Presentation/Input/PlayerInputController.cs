using UnityEngine;
using Business.Battle;
using Presentation.BattlePresentation;
namespace Presentation.Inputs
{
    /// <summary>
    /// 玩家输入控制器 - 输入适配器
    /// 职责：读取键盘硬件输入，翻译为战斗意图并缓存
    /// 规则：不持有业务会话，不主动调用逻辑，只暴露当前输入供上层读取
    /// </summary>
    public class PlayerInputController : MonoBehaviour
    {

        [Header("Movement Keys")]
        [SerializeField] private KeyCode leftKey = KeyCode.A;
        [SerializeField] private KeyCode rightKey = KeyCode.D;
        [SerializeField] private KeyCode downKey = KeyCode.S;
        [SerializeField] private KeyCode upKey = KeyCode.W;

        [Header("Attack Key")]
        [SerializeField] private KeyCode attackKey = KeyCode.J;

        [Header("Substitution Key")]
        [SerializeField] private KeyCode substitutionKey = KeyCode.K;
        /// <summary>
        /// 当前帧输入意图 - 只读属性，供上层读取
        /// </summary>
        public BattleInput CurrentInput { get; private set; }


        /// <summary>
        /// 等待 FixedUpdate 消费的攻击事件。
        /// </summary>
        private bool _pendingAttack;

        /// <summary>
        /// 等待 FixedUpdate 消费的替身事件。
        /// </summary>
        private bool _pendingSubstitution;

        /// <summary>
        /// 攻击键按下瞬间记录的水平输入。
        /// </summary>
        private float _pendingAttackDirectionX;

        private void Update()
        {
            float moveX = ReadAxis(rightKey, leftKey);
            float moveZ = ReadAxis(upKey, downKey);
            // 只做一件事：采集硬件输入，翻译为标准意图
            CurrentInput = new BattleInput
            {
                moveDirX =  moveX,
                moveDirZ =  moveZ
            };
            // GetKeyDown 只能在 Update 中可靠读取。
            if (Input.GetKeyDown(attackKey) && !_pendingAttack)
            {
                _pendingAttack = true;
                _pendingAttackDirectionX = moveX;
            }

            if (Input.GetKeyDown(substitutionKey))
            {
                _pendingSubstitution = true;
            }
        }

        public BattleInput ConsumeInput()
        {
            BattleInput input = CurrentInput;

            input.attackPressed = _pendingAttack;
            input.attackDirectionX =
                _pendingAttack
                    ? _pendingAttackDirectionX
                    : 0f;
            input.substitutePressed = _pendingSubstitution;

            // 攻击事件只允许被消费一次。
            _pendingAttack = false;
            _pendingAttackDirectionX = 0f;
            _pendingSubstitution = false;

            return input;
        }

         private float ReadAxis(KeyCode positiveKey, KeyCode negativeKey)
        {
            float value = 0f;

            if (Input.GetKey(positiveKey))
            {
                value += 1f;
            }

            if (Input.GetKey(negativeKey))
            {
                value -= 1f;
            }

            return value;
        }
    }
    //输入的采样，后续需要增加输入缓冲
}
