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
            ["editor_open"] = "编制设置",
            ["editor_name"] = "方案名称（修改后保存即重命名）",
            ["editor_capacity"] = "手动容量（普通兵名额会扣除英雄）",
            ["editor_search"] = "搜索兵种名称或内部ID",
            ["editor_ratio"] = "当前目标比例（%）",
            ["editor_save"] = "保存并使用",
            ["editor_cancel"] = "取消",
            ["editor_new"] = "新建方案",
            ["editor_copy"] = "复制方案",
            ["editor_delete"] = "删除方案",
            ["editor_confirm_delete"] = "确认删除方案",
            ["editor_next_preset"] = "下一方案",
            ["editor_next_target"] = "下一目标",
            ["editor_remove"] = "移除当前目标",
            ["editor_next_match"] = "下一搜索结果",
            ["editor_add"] = "添加当前结果",
            ["editor_auto"] = "容量：自动（点击切换）",
            ["editor_manual"] = "容量：手动（点击切换）",
            ["editor_new_name"] = "新方案",
            ["editor_copy_name"] = "方案副本",
            ["editor_no_targets"] = "尚无目标，请搜索并添加。",
            ["editor_target"] = "目标 {INDEX}/{COUNT}：{NAME}（{ID}）",
            ["editor_unavailable_troop"] = "兵种不可用",
            ["editor_searching"] = "正在准备兵种搜索…",
            ["editor_no_matches"] = "没有匹配的普通兵种。",
            ["editor_match"] = "结果 {INDEX}/{COUNT}：{NAME}（{ID}）",
            ["editor_preview"] = "英雄 {HEROES} / 普通兵容量 {CAPACITY}\n已分配 {ASSIGNED}% / 未分配 {PERCENT}%\n自由名额 {FREE} / 当前目标人数 {QUOTA}",
            ["editor_preview_over"] = "手动容量高于游戏上限！\n英雄 {HEROES} / 普通兵容量 {CAPACITY}\n已分配 {ASSIGNED}% / 未分配 {PERCENT}%\n自由名额 {FREE} / 当前目标人数 {QUOTA}",
            ["editor_error_InvalidPercentageText"] = "比例须为有效小数，不能包含千位分隔符或过多小数位。",
            ["editor_error_InvalidPercentage"] = "单项比例必须在0至100之间。",
            ["editor_error_PercentageTotalExceeded"] = "比例合计超过100%，请调整后再保存或切换方案。",
            ["editor_error_InvalidCapacityText"] = "容量须为0至2147483647之间的整数。",
            ["editor_error_PresetNameRequired"] = "请输入方案名称。",
            ["editor_error_ConfigurationTextTooLong"] = "方案名称或兵种ID过长。",
            ["editor_error_DuplicateTarget"] = "该兵种已经是目标。",
            ["editor_error_LastPresetRequired"] = "至少需要保留一套方案。",
            ["editor_error_StaleEditSession"] = "部队培养分配已经变化，请取消后重新打开设置，避免覆盖新数据。",
            ["editor_error_CapacityUnavailable"] = "容量数据正在更新，请稍候。",
            ["editor_error_SearchTooLong"] = "搜索内容最多128个字符。",
            ["editor_error_fallback"] = "暂时无法保存，请检查输入或取消后重新打开设置。",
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

        public static string EditorError(string issue)
        { string key = "editor_error_" + issue; return Get(Defaults.ContainsKey(key) ? key : "editor_error_fallback"); }

        public static string Get(string key, params object[] replacements)
        {
            var text = new TextObject("{=tcp_" + key + "}" + Defaults[key]);
            for (int i = 0; i < replacements.Length; i += 2)
                text.SetTextVariable((string)replacements[i], replacements[i + 1].ToString());
            return text.ToString();
        }
    }
}
