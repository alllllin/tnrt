using System;
using System.Collections.Generic;

namespace Presentation.UI
{
    /// <summary>
    /// 角色页的交互逻辑：单选、默认选中、列表与详情一起刷新。
    /// 不直接依赖界面组件，通过 Refreshed 事件把两份数据交给 View。
    /// </summary>
    public sealed class CharacterController : IDisposable
    {
        private readonly CharacterModel model;

        private int? selectedId;
        private bool disposed;

        /// <summary>
        /// 一次刷新同时给出列表（含 IsSelected）和详情（无选中时 detail 为 null）。
        /// </summary>
        public event Action<IReadOnlyList<CharacterViewData>, CharacterDetailViewData> Refreshed;

        public CharacterController(CharacterModel model)
        {
            this.model = model ?? throw new ArgumentNullException(nameof(model));
            model.Changed += Refresh;
        }

        /// <summary>
        /// 收到服务器数据后调用：整份替换并立即刷新一次。
        /// </summary>
        public void SetOwned(IReadOnlyList<int> characterIds)
        {
            if (disposed)
            {
                return;
            }

            model.SetOwned(characterIds);
        }

        /// <summary>
        /// 点击列表项。同一个角色重复点击不刷新。
        /// </summary>
        public void Select(int characterId)
        {
            if (disposed || selectedId == characterId)
            {
                return;
            }

            selectedId = characterId;
            Refresh();
        }

        private void Refresh()
        {
            if (disposed)
            {
                return;
            }

            IReadOnlyList<CharacterViewData> items = model.BuildList(selectedId);

            if (items.Count == 0)
            {
                // 没有可用角色：整页清空。
                selectedId = null;
            }
            else if (!selectedId.HasValue || !Contains(items, selectedId.Value))
            {
                // 首次打开，或原来选中的角色已不可用：落到第一个。
                selectedId = items[0].CharacterId;
                items = model.BuildList(selectedId);
            }

            CharacterDetailViewData detail = selectedId.HasValue
                ? model.BuildDetail(selectedId.Value)
                : null;

            Refreshed?.Invoke(items, detail);
        }

        private static bool Contains(IReadOnlyList<CharacterViewData> items, int characterId)
        {
            for (int index = 0; index < items.Count; index++)
            {
                if (items[index].CharacterId == characterId)
                {
                    return true;
                }
            }

            return false;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            model.Changed -= Refresh;
        }
    }
}
