using System;
using System.Collections.Generic;
using Data.CommonData;
using Data.Config;

namespace Presentation.UI
{
    /// <summary>
    /// 角色数据：把服务端给的"已解锁角色 id"和角色配置合并成界面要用的数据。
    /// 只描述"我有哪些角色"，不持有选中状态。
    /// </summary>
    public sealed class CharacterModel
    {
        private readonly List<int> ownedIds = new List<int>();

        public event Action Changed;

        /// <summary>
        /// 用服务器快照替换整份角色列表。id 去重、只保留正数，按 Id 升序。
        /// </summary>
        public void SetOwned(IReadOnlyList<int> characterIds)
        {
            ownedIds.Clear();

            if (characterIds != null)
            {
                var seen = new HashSet<int>();
                foreach (int characterId in characterIds)
                {
                    if (characterId > 0 && seen.Add(characterId))
                    {
                        ownedIds.Add(characterId);
                    }
                }
            }

            ownedIds.Sort();
            Changed?.Invoke();
        }

        /// <summary>
        /// 生成列表数据。配置缺失或已禁用的角色会被跳过，因此数量可能少于 ownedIds。
        /// </summary>
        public IReadOnlyList<CharacterViewData> BuildList(int? selectedId)
        {
            var result = new List<CharacterViewData>(ownedIds.Count);
            foreach (int characterId in ownedIds)
            {
                CharacterCollectionConfig config = GetEnabledConfig(characterId);
                if (config == null)
                {
                    continue;
                }

                result.Add(new CharacterViewData
                {
                    CharacterId = config.Id,
                    Name = config.CharacterName,
                    IconAddress = config.IconAddress,
                    StarCount = GetStarCount(config.Rarity),
                    IsSelected = selectedId == characterId
                });
            }

            return result;
        }

        /// <summary>
        /// 生成详情数据。配置不可用时返回 null。
        /// </summary>
        public CharacterDetailViewData BuildDetail(int characterId)
        {
            CharacterCollectionConfig config = GetEnabledConfig(characterId);
            if (config == null)
            {
                return null;
            }

            return new CharacterDetailViewData
            {
                Name = config.CharacterName,
                // 等级系统还没做（o10），先固定占位。
                LevelText = "Lv.1",
                StarCount = GetStarCount(config.Rarity),
                Story = config.Description
            };
        }

        private static CharacterCollectionConfig GetEnabledConfig(int characterId)
        {
            if (!ConfigManager.Instance.IsInitialized)
            {
                return null;
            }

            CharacterCollectionConfig config =
                ConfigManager.Instance.GetConfig<CharacterCollectionConfig>(characterId);
            if (config == null || !config.Enabled)
            {
                return null;
            }

            return config;
        }

        // 与物品的星级规则保持一致：C=1、B=2、A=2、S=3。
        private static int GetStarCount(CharacterRarity rarity)
        {
            switch (rarity)
            {
                case CharacterRarity.B: return 2;
                case CharacterRarity.A: return 2;
                case CharacterRarity.S: return 3;
                default: return 1;
            }
        }
    }
}
