using System.Collections.Generic;
using TaleWorlds.Localization;

namespace TroopCompositionPlanner.Game.UI
{
    internal static class PlannerText
    {
        // One catalog for all new text. Stable localization keys permit later language files.
        private static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            ["title"] = "编制概览",
            ["close"] = "收起编制概览",
            ["waiting"] = "正在更新编制统计…",
            ["unavailable"] = "编制数据暂不可用，请稍候。",
            ["incomplete"] = "部分兵种数据无法核验，相关汇总显示“无法核验”。",
            ["unknown"] = "无法核验",
            ["scheme"] = "当前方案：{NAME}",
            ["capacity"] = "规划容量 {PLAN} / 游戏上限 {LIMIT}",
            ["members"] = "成员 {MEMBERS} / 英雄 {HEROES} / 伤兵 {WOUNDED}",
            ["soldiers"] = "普通兵 {SOLDIERS} / 可分配容量 {CAPACITY}",
            ["targets"] = "目标现役 {ACTIVE} / 培养 {TRAINING}",
            ["deficit"] = "编制缺额 {DEFICIT} / 终级兵缺额 {FINAL}",
            ["free"] = "自由名额 {SLOTS} / 占用 {USED} / 超自由 {OVER}",
            ["ratio"] = "未分配比例 {PERCENT}% / 非目标兵 {NONTARGET}",
            ["uncertain"] = "待分配 {UNASSIGNED} / 异常成员 {UNRESOLVED}",
            ["prisoners"] = "俘虏 {PRISONERS} / 已识别潜在补员 {POTENTIAL}",
            ["empty"] = "当前方案尚无目标兵种；完整方案编辑将在后续阶段接入。",
            ["overflow"] = "超规划 {PLAN} / 超游戏上限 {GAME} / 英雄超占 {HEROES}",
            ["hint"] = "根据玩家侧临时名册统计，包含尚未完成的转移变化。培养仅表示升级路线理论可达。俘虏潜在补员不抵扣现役缺额，可招募数量尚未核验。"
        };

        public static string Get(string key, params object[] replacements)
        {
            var text = new TextObject("{=tcp_" + key + "}" + Defaults[key]);
            for (int i = 0; i < replacements.Length; i += 2)
                text.SetTextVariable((string)replacements[i], replacements[i + 1].ToString());
            return text.ToString();
        }
    }
}
