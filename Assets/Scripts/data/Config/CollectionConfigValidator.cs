using System;
using System.Collections.Generic;
using Data.CommonData;

namespace Data.Config
{
    /// <summary>
    /// 角色收集配置的业务校验器。
    /// ConfigTable 负责单表 ID 校验，本类负责字段和跨表关系校验。
    /// </summary>
    internal static class CollectionConfigValidator
    {
        public static bool Validate(
            List<ItemConfig> itemConfigs,
            List<CharacterCollectionConfig> characterConfigs,
            List<BattleCharacterConfig> battleCharacterConfigs,
            out List<string> errors)
        {
            errors = new List<string>();

            ValidateItems(itemConfigs, errors);
            ValidateCharacters(characterConfigs, errors);
            ValidateCharacterRelations(
                itemConfigs,
                characterConfigs,
                battleCharacterConfigs,
                errors);

            return errors.Count == 0;
        }

        private static void ValidateItems(
            List<ItemConfig> itemConfigs,
            List<string> errors)
        {
            if (itemConfigs == null || itemConfigs.Count == 0)
            {
                errors.Add("ItemConfig 配置表为空");
                return;
            }

            HashSet<int> ids = new HashSet<int>();
            for (int i = 0; i < itemConfigs.Count; i++)
            {
                ItemConfig config = itemConfigs[i];
                if (config == null)
                {
                    errors.Add($"ItemConfig 第 {i} 条记录为空");
                    continue;
                }

                if (config.Id <= 0)
                {
                    errors.Add($"ItemConfig 的 ID 必须大于 0，索引: {i}");
                }

                if (!ids.Add(config.Id))
                {
                    errors.Add($"ItemConfig 存在重复 ID: {config.Id}");
                }

                if (!Enum.IsDefined(typeof(ItemType), config.ItemType))
                {
                    errors.Add($"ItemConfig {config.Id} 的 ItemType 无效: {config.ItemType}");
                }

                if (string.IsNullOrWhiteSpace(config.ItemName))
                {
                    errors.Add($"ItemConfig {config.Id} 的 ItemName 不能为空");
                }

                if (string.IsNullOrWhiteSpace(config.Description))
                {
                    errors.Add($"ItemConfig {config.Id} 的 Description 不能为空");
                }

                if (string.IsNullOrWhiteSpace(config.IconAddress))
                {
                    errors.Add($"ItemConfig {config.Id} 的 IconAddress 不能为空");
                }

                if (config.DisplayOrder < 0)
                {
                    errors.Add($"ItemConfig {config.Id} 的 DisplayOrder 不能小于 0");
                }
            }
        }

        private static void ValidateCharacters(
            List<CharacterCollectionConfig> characterConfigs,
            List<string> errors)
        {
            if (characterConfigs == null || characterConfigs.Count == 0)
            {
                errors.Add("CharacterCollectionConfig 配置表为空");
                return;
            }

            HashSet<int> ids = new HashSet<int>();
            for (int i = 0; i < characterConfigs.Count; i++)
            {
                CharacterCollectionConfig config = characterConfigs[i];
                if (config == null)
                {
                    errors.Add($"CharacterCollectionConfig 第 {i} 条记录为空");
                    continue;
                }

                if (config.Id <= 0)
                {
                    errors.Add($"CharacterCollectionConfig 的 ID 必须大于 0，索引: {i}");
                }

                if (!ids.Add(config.Id))
                {
                    errors.Add($"CharacterCollectionConfig 存在重复 ID: {config.Id}");
                }

                if (string.IsNullOrWhiteSpace(config.CharacterName))
                {
                    errors.Add($"角色 {config.Id} 的 CharacterName 不能为空");
                }

                if (string.IsNullOrWhiteSpace(config.Description))
                {
                    errors.Add($"角色 {config.Id} 的 Description 不能为空");
                }

                if (string.IsNullOrWhiteSpace(config.IconAddress))
                {
                    errors.Add($"角色 {config.Id} 的 IconAddress 不能为空");
                }

                if (config.ShardItemId <= 0)
                {
                    errors.Add($"角色 {config.Id} 的 ShardItemId 必须大于 0");
                }

                if (config.SynthesizeRequired <= 0)
                {
                    errors.Add($"角色 {config.Id} 的 SynthesizeRequired 必须大于 0");
                }

                if (config.DisplayOrder < 0)
                {
                    errors.Add($"角色 {config.Id} 的 DisplayOrder 不能小于 0");
                }
            }
        }

        private static void ValidateCharacterRelations(
            List<ItemConfig> itemConfigs,
            List<CharacterCollectionConfig> characterConfigs,
            List<BattleCharacterConfig> battleCharacterConfigs,
            List<string> errors)
        {
            Dictionary<int, ItemConfig> itemsById = BuildItemMap(itemConfigs);
            Dictionary<int, BattleCharacterConfig> battlesById =
                BuildBattleCharacterMap(battleCharacterConfigs);
            HashSet<int> usedShardItemIds = new HashSet<int>();

            if (characterConfigs == null)
            {
                return;
            }

            for (int i = 0; i < characterConfigs.Count; i++)
            {
                CharacterCollectionConfig character = characterConfigs[i];
                if (character == null)
                {
                    continue;
                }

                if (!itemsById.TryGetValue(character.ShardItemId, out ItemConfig shardItem))
                {
                    errors.Add(
                        $"角色 {character.Id} 引用了不存在的碎片物品 {character.ShardItemId}");
                }
                else
                {
                    if (shardItem.ItemType != ItemType.CharacterShard)
                    {
                        errors.Add(
                            $"角色 {character.Id} 关联的物品 {character.ShardItemId} 不是角色碎片");
                    }

                    if (!usedShardItemIds.Add(character.ShardItemId))
                    {
                        errors.Add(
                            $"角色碎片 {character.ShardItemId} 被多个角色配置使用");
                    }

                    if (character.Enabled && !shardItem.Enabled)
                    {
                        errors.Add(
                            $"启用角色 {character.Id} 关联了未启用的碎片 {character.ShardItemId}");
                    }
                }

                if (character.Enabled && !battlesById.ContainsKey(character.Id))
                {
                    errors.Add(
                        $"启用角色 {character.Id} 缺少对应的 BattleCharacterConfig");
                }
            }
        }

        private static Dictionary<int, ItemConfig> BuildItemMap(
            List<ItemConfig> configs)
        {
            Dictionary<int, ItemConfig> result = new Dictionary<int, ItemConfig>();
            if (configs == null)
            {
                return result;
            }

            for (int i = 0; i < configs.Count; i++)
            {
                ItemConfig config = configs[i];
                if (config != null && !result.ContainsKey(config.Id))
                {
                    result.Add(config.Id, config);
                }
            }

            return result;
        }

        private static Dictionary<int, BattleCharacterConfig> BuildBattleCharacterMap(
            List<BattleCharacterConfig> configs)
        {
            Dictionary<int, BattleCharacterConfig> result =
                new Dictionary<int, BattleCharacterConfig>();
            if (configs == null)
            {
                return result;
            }

            for (int i = 0; i < configs.Count; i++)
            {
                BattleCharacterConfig config = configs[i];
                if (config != null && !result.ContainsKey(config.Id))
                {
                    result.Add(config.Id, config);
                }
            }

            return result;
        }
    }
}
