#!/usr/bin/env python3
"""检查场景稿是否符合“双层格式”。

用法：
    python tools/narrative/lint_scripts.py docs/narrative --facts docs/narrative/NARRATIVE_FACTS.md

    主线（P0、M00–M16）正文下限默认 2000 汉字，名册案与地区线（RC、ST）默认 1500。
    人物对白行（“名字：……”或“名字（动作）：……”）不按设计元话检查，角色可以说“我不能把……”。

规则：
    正文 = 文件中第一个以“## 实现注记”开头的标题之前的全部内容。
    缺少“## 实现注记”的文件仍检查全部正文，但判定为违规。
    正文里不许出现：设计元话（只有……才、仅在……时、不凭空、不自动……）、
    反引号事实名、“[条件”、“M数字”式的设计术语（标题与链接除外）。
    规则句占比不得超过 12%。正文汉字数不得低于下限（默认 2000，可调）。
    注记里引用的事实名必须已在事实表登记（给了 --facts 才检查）。
退出码：有违规为 1，全部通过为 0，参数或输入错误为 2。
"""
import argparse
from collections import Counter
import glob
import os
import re
import sys

HAN = re.compile(r'[\u4e00-\u9fff]')

# 设计元话：这类句子是写给实现者的，不是写给读者的
META = re.compile(
    r'不凭空|不自动|不预演|不冒称|不伪造|不宣称|不新增|不强行|不播放'
    r'|不借[^，。\n]{0,6}之口'
    r'|不(能|得)(把|用|借|凭|替|当作|让|假|写|算|等同)'
    r'|只有[^。\n]{0,40}才(写|记|播放|出现|成立|算|能|可)'
    r'|仅(在|当)[^。\n]{0,40}(时|才)'
    r'|仅[^。\n]{0,30}(出现|播放|成立|记录|写入)'
    r'|（仅|（若|（只有|（记录|（写入'
)
COND_TAG = re.compile(r'\[条件|\[以下|\[仅')
BACKTICK = re.compile(r'`[^`\n]+`')
M_TERM = re.compile(r'M\d{2}|RC-\d{2}|ST-\d{2}')
# A Markdown H2 needs horizontal whitespace after the marker; never span lines.
NOTES_HEAD = re.compile(r'^ {0,3}##[ \t]+实现注记', re.M)
# Stage directions may contain colons and exceed twenty characters.
# Only a colon after the closing parenthesis starts speech.
DIALOGUE = re.compile(
    r'^\s*[^\s：:（(\[〔【，。！？；、…“”‘’]{1,10}'
    r'(?:（[^）\n]*）|\([^)\n]*\))?[ \t]*[：:]'
)


def han(s):
    return len(HAN.findall(s))


def split_layers(text):
    m = NOTES_HEAD.search(text)
    if not m:
        return text, ''
    return text[:m.start()], text[m.start():]


def load_fact_ids(path):
    ids = set()
    if path is None:
        return ids
    with open(path, encoding='utf-8') as facts:
        for line in facts:
            m = re.match(r'^\|\s*`?([a-z][a-z0-9_]+)`?\s*\|', line)
            if m:
                ids.add(m.group(1))
    if not ids:
        raise ValueError('未找到登记的事实名：%s' % path)
    return ids


def strip_title_and_links(body):
    lines = []
    for l in body.splitlines():
        if l.startswith('# '):
            continue
        l = re.sub(r'\[[^\]]*\]\([^)]*\)', '', l)
        lines.append(l)
    return '\n'.join(lines)


def strip_dialogue(body):
    return '\n'.join('' if DIALOGUE.match(l) else l for l in body.splitlines())


def check(path, fact_ids, min_han):
    text = open(path, encoding='utf-8').read()
    body, notes = split_layers(text)
    narration = strip_dialogue(body)
    has_notes = bool(notes)
    probs = []
    n_han = han(body)
    if not has_notes:
        probs.append(('缺少实现注记', 1, ['## 实现注记']))

    meta_hits = [m.group(0) for m in META.finditer(narration)]
    if meta_hits:
        probs.append(('设计元话', len(meta_hits), meta_hits[:3]))
    cond = COND_TAG.findall(body)
    if cond:
        probs.append(('条件标签', len(cond), cond[:3]))
    bt = BACKTICK.findall(body)
    if bt:
        probs.append(('正文里的反引号事实名', len(bt), bt[:3]))
    clean = strip_title_and_links(body)
    mt = M_TERM.findall(clean)
    if mt:
        probs.append(('设计术语（章号/案号）', len(mt), mt[:3]))

    sents = re.split(r'(?<=[。！？\n])', narration)
    rule_han = sum(han(s) for s in sents if META.search(s) or COND_TAG.search(s) or BACKTICK.search(s))
    ratio = rule_han / n_han if n_han else 0
    if ratio > 0.12:
        probs.append(('规则句占比超过 12%', round(ratio * 100), []))

    if n_han < min_han:
        probs.append(('正文过短', n_han, ['下限 %d' % min_han]))

    if fact_ids and has_notes:
        used = set(re.findall(r'`([a-z][a-z0-9_]+)`', notes))
        unknown = sorted(u for u in used if u not in fact_ids)
        if unknown:
            probs.append(('注记里引用了未登记的事实名', len(unknown), unknown[:5]))

    return n_han, has_notes, ratio, probs


def require_complete_inventory(files, ap):
    """The current Return v1.2 baseline has 29 named scenes."""
    chapters = (
        ['P0'] + ['M%02d' % i for i in range(17)]
        + ['RC%02d' % i for i in range(1, 6)]
        + ['ST%02d' % i for i in range(1, 7)]
    )
    expected = {'SCENE_SCRIPT_%s.md' % chapter for chapter in chapters}
    counts = Counter(os.path.basename(path) for path in files)
    missing = sorted(expected - counts.keys())
    unexpected = sorted(counts.keys() - expected)
    duplicates = sorted(name for name, count in counts.items() if count > 1)
    problems = []
    for label, names in (('缺少场景', missing), ('未知场景', unexpected),
                         ('重复场景', duplicates)):
        if names:
            problems.append(label + '：' + ', '.join(names))
    if problems:
        ap.error('--require-complete：' + '；'.join(problems))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('target')
    ap.add_argument('--facts', help='用于核验注记中事实名的登记表')
    ap.add_argument('--min-han', type=int, default=2000, help='主线正文下限')
    ap.add_argument('--min-han-side', type=int, default=1500, help='RC/ST 正文下限')
    ap.add_argument('--require-complete', action='store_true',
                    help='要求归来 v1.2 的全部 29 份场景稿各出现一次')
    a = ap.parse_args()

    if os.path.isdir(a.target):
        files = sorted(glob.glob(os.path.join(a.target, '**', 'SCENE_SCRIPT_*.md'), recursive=True))
        if not files:
            ap.error('目录中未找到 SCENE_SCRIPT_*.md：%s' % a.target)
    else:
        if a.require_complete:
            ap.error('--require-complete 需要场景稿目录')
        files = [a.target]
    if a.require_complete:
        require_complete_inventory(files, ap)
    try:
        ids = load_fact_ids(a.facts)
    except (OSError, ValueError) as err:
        ap.error('--facts 无法用于核验：%s' % err)

    bad = 0
    print('%-28s %6s %6s %6s  %s' % ('文件', '正文字', '有注记', '规则%', '结果'))
    for f in files:
        side = re.match(r'SCENE_SCRIPT_(RC|ST)', os.path.basename(f))
        n, has_notes, ratio, probs = check(f, ids, a.min_han_side if side else a.min_han)
        status = '通过' if not probs else '未通过(%d项)' % len(probs)
        print('%-28s %6d %6s %5.0f%%  %s' % (os.path.basename(f), n, '是' if has_notes else '否', ratio * 100, status))
        for name, cnt, ex in probs:
            ex_s = ' / '.join(str(e)[:24] for e in ex)
            print('    - %s：%s%s' % (name, cnt, ('  例：' + ex_s) if ex_s else ''))
        if probs:
            bad += 1
    print('\n共 %d 份，未通过 %d 份。' % (len(files), bad))
    sys.exit(1 if bad else 0)


if __name__ == '__main__':
    main()
