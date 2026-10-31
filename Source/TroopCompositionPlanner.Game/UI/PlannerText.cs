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
            ["configuration_preserved"] = "方案数据损坏或格式不受支持，已保留原始数据并暂停编辑；当前使用临时空方案。",
            ["configuration_unavailable"] = "方案数据读取或同步失败，已暂停编辑及方案写入。请保留原存档并检查日志。",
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
            ["prisoner_types"] = "俘虏目标 {TARGET} / 前置 {PREDECESSOR} / 多向 {AMBIGUOUS}",
            ["prisoner_other"] = "俘虏非目标 {OTHER} / 未知 {UNKNOWN} / 英雄 {HEROES}",
            ["prisoner_ready"] = "目标体系可招募：{READY}",
            ["prisoner_target"] = "[T] 目标俘虏",
            ["prisoner_training"] = "[^] 前置俘虏",
            ["prisoner_ambiguous"] = "[Y] 多向俘虏",
            ["prisoner_unresolved"] = "[?] 无法核验",
            ["prisoner_heading"] = "{NAME}\n兵种ID：{ID}\n俘虏 {COUNT} / 其中伤兵 {WOUNDED}",
            ["prisoner_target_hint"] = "目标兵种俘虏：单独计为潜在补员，尚未招募，不计入现役。",
            ["prisoner_training_hint"] = "目标前置俘虏：招募后理论上可以培养至唯一目标，当前不计入成员培养。",
            ["prisoner_ambiguous_hint"] = "多目标前置俘虏：理论可达多个目标。每名仅计一次潜在补员；成员培养方向分配不应用于俘虏，也不重复计入各目标培养。",
            ["prisoner_unresolved_hint"] = "目录缺失或路径异常，无法可靠核验。不猜测目标身份，不计入已识别潜在补员；已知路线仅供排查。",
            ["prisoner_direction"] = "理论目标：{NAME}（{ID}）",
            ["prisoner_ready_hint"] = "当前可招募人数尚未核验，请以原版招募界面为准；潜在补员不等于当前可招募人数。",
            ["prisoner_boundary"] = "俘虏不占成员编制，不计入现役、培养或英雄预留，不抵扣两类缺额。伤兵已包含在俘虏人数中。升级树只表示理论可达，不保证当前满足招募、升级或资源条件。本MOD不执行招募或转移。",
            ["empty"] = "当前方案尚无目标兵种；完整方案编辑将在后续阶段接入。",
            ["overflow"] = "超规划 {PLAN} / 超游戏上限 {GAME} / 英雄超占 {HEROES}",
            ["hint"] = "根据玩家侧临时名册统计，包含尚未完成的转移变化。培养仅表示升级路线理论可达。俘虏潜在补员不抵扣现役缺额，可招募数量尚未核验。",
            ["target_title"] = "目标兵种明细（悬停兵种名称查看说明）",
            ["target_previous"] = "上一页",
            ["target_next"] = "下一页",
            ["target_page"] = "{PAGE}/{PAGES}页 · 共{TOTAL}种",
            ["target_name"] = "{NAME}（{PERCENT}%）",
            ["target_counts"] = "目标 {QUOTA} / 现役 {ACTIVE} / 培养 {TRAINING}",
            ["target_gaps"] = "编制缺 {DEFICIT} / 终级兵缺 {FINAL} / 超额 {EXCESS}",
            ["target_missing"] = "当前目录缺失该目标或目标类型无效，相关人数无法核验；比例和规划配额仍保留。",
            ["target_partial"] = "成员中存在无法核验项；培养及缺额按已识别数据计算，请结合概览警告解读。",
            ["target_hint"] = "{NAME}\n兵种ID：{ID}\n比例 {PERCENT}% / 目标 {QUOTA}\n现役 {ACTIVE} / 培养 {TRAINING}\n编制缺额 {DEFICIT} / 终级兵缺额 {FINAL} / 超额 {EXCESS}\n编制缺额计入有效培养人数；终级兵缺额仅扣除现役目标兵。超额为现役与有效培养合计超过配额的部分。\n培养只表示升级路线理论可达，不保证当前可升级。俘虏不抵扣这两类缺额。\n{NOTICE}",
            ["member_target"] = "[T] 目标",
            ["member_training"] = "[^] 培养",
            ["member_ambiguous"] = "[Y] 待分配",
            ["member_assigned"] = "[Y] 已分配",
            ["member_nontarget"] = "[!] 非目标",
            ["member_overflow"] = "[!] 超自由",
            ["member_unresolved"] = "[?] 无法核验",
            ["member_heading"] = "{NAME}\n兵种ID：{ID}\n成员 {COUNT} / 其中伤兵 {WOUNDED}",
            ["member_target_hint"] = "目标兵种：计入本目标现役，不重复计为其他目标的培养兵。",
            ["member_training_hint"] = "唯一目标培养兵：本行成员计入该目标的培养人数。",
            ["member_ambiguous_hint"] = "多目标分支：已分配 {ASSIGNED} / 待分配 {UNASSIGNED}。仅已生效分配计入对应目标培养；未分配部分不抵扣任一目标缺额。",
            ["member_nontarget_hint"] = "非目标兵种：不计入任一目标现役或培养，仍占用自由名额。当前已识别数据中全队未超自由名额。自由名额 {SLOTS} / 占用 {USED}。",
            ["member_overflow_hint"] = "非目标兵种，队伍已超过自由名额。自由名额 {SLOTS} / 全队占用 {USED} / 超自由 {OVER}。占用同时包含目标超额、待分配和无法核验成员，不能将全队超额归因于本行。",
            ["member_unresolved_hint"] = "无法可靠核验：目录缺失或升级路径异常；不当作确定的非目标兵，也不猜测可升级方向。相关成员仍占用自由名额。已知路线仅供排查，不自动计入培养。",
            ["member_direction"] = "\n目标 {NAME}（{ID}）\n目标 {QUOTA} / 现役 {ACTIVE} / 培养 {TRAINING}\n编制缺额 {DEFICIT} / 终级兵缺额 {FINAL} / 超额 {EXCESS}",
            ["member_direction_assigned"] = "\n本来源向此目标的有效分配：{COUNT}",
            ["member_more"] = "另有 {COUNT} 个理论可达目标；完整目标统计见编制概览。",
            ["member_partial"] = "部分目录或成员无法核验；当前统计基于已识别数据，未知目标的人数不作0。",
            ["member_boundary"] = "培养只代表升级树理论可达，不保证技能、资源等条件已满足或当前可升级。编制缺额扣除现役和有效培养；终级兵缺额只扣现役。伤兵已包含在成员数中，俘虏不抵扣缺额。"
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
