# Parse schema.sql and write Graphviz DOT files for the ERD images.
# usage: npm run build (see package.json)
import re, sys, os, html, collections

SQL, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
s = open(SQL, encoding='utf-8').read()

DOMAINS = [
    ('01-account', '① 계정 · 기획사', ['user_account', 'agency', 'facility'], '#DCE7F7', '#3B6CB7'),
    ('02-artist', '② 아티스트 · 일감', ['artist', 'artist_skill', 'recruit_candidate', 'recruit_roll', 'training', 'gig', 'gig_assignment'], '#E7DEF6', '#6E4BB0'),
    ('03-music', '③ 음악 마스터', ['session', 'genre', 'genre_session', 'song', 'song_stem'], '#DCF0E3', '#2E7D4F'),
    ('04-production', '④ 제작 · 발매 · 해금', ['production', 'production_slot', 'release', 'unlocked_song'], '#FCE6CC', '#B5651D'),
    ('05-auction', '⑤ 경매', ['auction_round', 'auction_lot', 'bid'], '#F8DADA', '#B23A3A'),
    ('06-mail', '⑥ 우편 · 재화 · 아이템', ['mail', 'currency_ledger', 'item', 'item_inventory'], '#F3EBC8', '#8A6D12'),
    ('07-ops', '⑦ 공통 · 운영', ['notification', 'chart_entry', 'admin_user', 'admin_audit_log', 'account_sanction', 'game_config', 'login_history'], '#E5E7EB', '#4B5563'),
]
KO = {
    'user_account': '로그인 계정', 'agency': '기획사', 'facility': '시설', 'artist': '아티스트', 'artist_skill': '세션별 숙련도',
    'recruit_candidate': '영입 후보', 'recruit_roll': '첫 영입 회차별 경험치', 'training': '훈련',
    'session': '세션', 'genre': '장르', 'genre_session': '장르별 세션',
    'song': '해금 곡', 'song_stem': '곡 스템', 'production': '제작', 'production_slot': '제작 슬롯', 'release': '발매',
    'unlocked_song': '해금 기록', 'auction_round': '경매 회차', 'auction_lot': '출품', 'bid': '입찰', 'mail': '우편',
    'currency_ledger': '재화 이력', 'item': '아이템', 'item_inventory': '아이템 보유', 'notification': '알림',
    'chart_entry': '주간 차트', 'admin_user': '운영자', 'admin_audit_log': '운영 이력', 'game_config': '밸런스 설정',
    'login_history': '로그인 기록', 'gig': '일감', 'gig_assignment': '일감 배정', 'account_sanction': '제재 기록',
}
DOM_OF = {t: d for d in DOMAINS for t in d[2]}
LEGEND = f'테이블 {len(DOM_OF)}개 · docs/05-data/schema.sql 기준 · 선 끝 ┼ 하나 · ┼○ 0 또는 1 · 까마귀발 여럿 · 굵은 컬럼명 = PK'
LEGEND_SHORT = '선 끝 ┼ 하나 · ┼○ 0 또는 1 · 까마귀발 여럿'
FONT = 'Malgun Gothic,Apple SD Gothic Neo,Noto Sans KR,sans-serif'

# ---------- parse ----------
tables = collections.OrderedDict()
for m in re.finditer(r'CREATE TABLE `(\w+)` \((.*?)\n\) ENGINE', s, re.S):
    name, body = m.group(1), m.group(2)
    cols, pk, uks, fks = [], [], [], []
    for line in body.split('\n'):
        t = line.strip().rstrip(',')
        cm = re.match(r'`(\w+)` ((?:BIGINT|INT|SMALLINT|TINYINT|VARCHAR|CHAR|BOOLEAN|TIMESTAMP|DATE|DATETIME|TEXT|DECIMAL)(?:\([^)]*\))?(?: UNSIGNED)?)(.*)', t)
        if cm:
            rest = cm.group(3)
            if 'GENERATED' in rest:
                continue
            cols.append({'name': cm.group(1), 'type': cm.group(2).lower(), 'null': 'NOT NULL' not in rest})
            continue
        if t.startswith('PRIMARY KEY'):
            pk = re.findall(r'`(\w+)`', t)
        elif t.startswith('UNIQUE KEY'):
            uks.append(re.findall(r'`(\w+)`', t.split('(', 1)[1]))
        fm = re.search(r'FOREIGN KEY \(([^)]*)\)\s*REFERENCES `(\w+)` \(([^)]*)\)', t)
        if fm:
            fks.append((re.findall(r'`(\w+)`', fm.group(1)), fm.group(2), re.findall(r'`(\w+)`', fm.group(3))))
    tables[name] = {'cols': cols, 'pk': pk, 'uks': uks, 'fks': fks}
# multi-line FKs and ALTER TABLE
for m in re.finditer(r'CONSTRAINT `\w+` FOREIGN KEY \(([^)]*)\)\s*\n\s*REFERENCES `(\w+)` \(([^)]*)\)', s):
    pass  # handled below by scanning each table body with newlines collapsed
for name, body in re.findall(r'CREATE TABLE `(\w+)` \((.*?)\n\) ENGINE', s, re.S):
    flat = re.sub(r'\s+', ' ', body)
    fks = [(re.findall(r'`(\w+)`', a), b, re.findall(r'`(\w+)`', c))
           for a, b, c in re.findall(r'FOREIGN KEY \(([^)]*)\) REFERENCES `(\w+)` \(([^)]*)\)', flat)]
    tables[name]['fks'] = fks
for a, b, c, d in re.findall(r'ALTER TABLE `(\w+)`\s+ADD CONSTRAINT `\w+` FOREIGN KEY \(([^)]*)\)\s+REFERENCES `(\w+)` \(([^)]*)\)', s):
    tables[a]['fks'].append((re.findall(r'`(\w+)`', b), c, re.findall(r'`(\w+)`', d)))

assert set(tables) == set(DOM_OF), set(tables) ^ set(DOM_OF)

# ---------- helpers ----------
def tw(text, size):
    return sum(size * (1.0 if ord(ch) > 0x2E7F else 0.6) for ch in text)

def block(lines):
    """lines: list of (html, plain, size). Returns an HTML table whose cells are wide enough for Korean."""
    w = int(max(tw(p, sz) for _, p, sz in lines) + 24)
    return ('<table border="0" cellborder="0" cellpadding="2">'
            + ''.join(f'<tr><td align="left" width="{w}">{h}</td></tr>' for h, _, _ in lines) + '</table>')

def flags(t, c):
    tb = tables[t]; f = []
    if c in tb['pk']: f.append('PK')
    if any(c in fk[0] for fk in tb['fks']): f.append('FK')
    if any(u == [c] for u in tb['uks']): f.append('UK')
    return ' '.join(f)

def fk_edges():
    out = []
    for t, tb in tables.items():
        for cols, ref, rcols in tb['fks']:
            c0 = cols[0]
            col = next(x for x in tb['cols'] if x['name'] == c0)
            # child side: unique on exactly these cols (or PK equal) -> one, else many
            unique = cols in tb['uks'] or cols == tb['pk'] or any(set(u) == set(cols) for u in tb['uks'])
            tail = 'teeodot' if unique else 'crowodot'
            head = 'teeodot' if col['null'] else 'teetee'
            if t == 'auction_lot' and ref == 'bid':
                head = 'teeodot'  # top_bid_id is nullable
            out.append((t, c0, ref, rcols[0], tail, head))
    return out

EDGES = fk_edges()

def table_label(t, full=True):
    d = DOM_OF[t]; tb = tables[t]
    title = f'{t}  {KO[t]}'
    w = int(max(tw(t, 15) * 1.15 + tw(KO[t], 13) + 48, 260))
    rows = [f'<tr><td colspan="3" bgcolor="{d[3]}" width="{w}" align="left"><font point-size="15"><b>{html.escape(t)}</b></font>'
            f'<font point-size="13" color="#57606A">&#160;&#160;&#160;{html.escape(KO[t])}</font></td></tr>']
    if full:
        for c in tb['cols']:
            fl = flags(t, c['name'])
            name = html.escape(c['name'])
            nm = f'<b>{name}</b>' if 'PK' in fl else name
            typ = html.escape(c['type'] + ('' if not c['null'] else '  null'))
            color = d[4] if fl else '#1F2328'
            rows.append(f'<tr><td port="{c["name"]}" align="left"><font color="{color}">{nm}</font></td>'
                        f'<td align="left"><font color="#57606A">{typ}</font></td>'
                        + (f'<td align="left"><font color="{d[4]}"><b>{fl}</b></font></td></tr>' if fl else '<td> </td></tr>'))
    return ('<<table border="1" color="#8C959F" cellborder="0" cellspacing="0" cellpadding="5" bgcolor="#FFFFFF">'
            + ''.join(rows) + '</table>>')

def ghost_label(t):
    d = DOM_OF[t]
    return (f'<<table border="1" color="#AFB8C1" style="dashed" cellborder="0" cellpadding="6" bgcolor="#F6F8FA">'
            f'<tr><td width="{int(tw(t, 12) + 60)}"><font color="#57606A">{html.escape(t)}  ({d[1].split()[0]})</font></td></tr></table>>')

RANKDIR = 'LR'
HEAD = f'''digraph ERD {{
  graph [rankdir={RANKDIR}, bgcolor="#FFFFFF", fontname="{FONT}", nodesep=0.5, ranksep=1.1, pad=0.5, splines=spline, newrank=true];
  node [shape=plain, fontname="{FONT}", fontsize=12];
  edge [color="#6E7781", penwidth=1.3, dir=both, arrowsize=0.9, fontname="{FONT}"];
'''

def edge_line(t, c, ref, rc, tail, head, ports=True):
    a = f'"{t}":"{c}"' if ports else f'"{t}"'
    b = f'"{ref}":"{rc}"' if ports else f'"{ref}"'
    color = DOM_OF[t][4]
    return f'  {b} -> {a} [arrowtail={head}, arrowhead={tail}, color="{color}"];'
    # drawn parent -> child so LR places parents left; tail end = parent side

def write(name, text):
    open(os.path.join(OUT, name + '.dot'), 'w', encoding='utf-8').write(text)

# ---------- full ERD (layout plan for full.js) ----------
# 선 = 외래키. 참조되는 표(PK)에서 나와 참조하는 표의 FK 컬럼으로 들어간다.
# 선 색은 출발한 표마다 다르고, 선 끝에 1 / N / 0..1을 글자로 적는다.
import json
PARENT_COLORS = ['#1F77B4', '#D62728', '#2CA02C', '#9467BD', '#FF7F0E', '#17BECF', '#8C564B',
                 '#E377C2', '#BCBD22', '#7F7F7F', '#393B79', '#AD494A', '#637939', '#843C39']
parents = []
for e in EDGES:
    if e[2] not in parents: parents.append(e[2])
PCOLOR = {p: PARENT_COLORS[i % len(PARENT_COLORS)] for i, p in enumerate(parents)}
CARD = {'teetee': '1', 'teeodot': '0..1', 'crowodot': 'N'}
LEGEND_FULL = '선 = 외래키: 참조되는 표의 PK → 참조하는 표의 FK 컬럼 · 선 색 = 출발한 표 · 선 끝 글자: 1 하나, N 여럿, 0..1 없거나 하나'
# 참조되는 쪽(계정·음악)을 왼쪽에, 참조하는 쪽(제작·경매·운영)을 오른쪽에 둔다. 블록 안에서도 부모 표가 왼쪽.
GRID = [['01-account', '03-music'], ['02-artist', '04-production'], ['05-auction', '06-mail', '07-ops']]
COLS = {
    '01-account': [['user_account'], ['agency'], ['facility']],
    '03-music': [['genre', 'session'], ['song', 'genre_session'], ['song_stem']],
    '02-artist': [['artist', 'gig'], ['artist_skill', 'recruit_candidate', 'training', 'gig_assignment'], ['recruit_roll']],
    '04-production': [['production'], ['production_slot', 'release'], ['unlocked_song']],
    '05-auction': [['auction_round'], ['auction_lot'], ['bid']],
    '06-mail': [['item'], ['mail', 'item_inventory', 'currency_ledger']],
    '07-ops': [['admin_user', 'game_config'], ['admin_audit_log', 'account_sanction', 'notification', 'login_history', 'chart_entry']],
}
assert sorted(t for c in COLS.values() for col in c for t in col) == sorted(tables)
# Connection-first layout for the full ERD (no domain boxes): agency in the middle, the 13 tables that point at it
# split into the columns right beside it, and every other table one column away from the tables it links to,
# so each foreign key joins neighbouring columns. Order inside a column is tuned by full.js.
LAYOUT = [
    ['login_history', 'admin_user', 'account_sanction', 'item', 'game_config'],
    ['user_account', 'facility', 'notification', 'currency_ledger', 'mail', 'item_inventory', 'admin_audit_log'],
    ['agency'],
    ['artist', 'recruit_candidate', 'gig_assignment', 'auction_lot', 'bid', 'song', 'production', 'release', 'unlocked_song'],
    ['artist_skill', 'recruit_roll', 'training', 'gig', 'auction_round', 'genre', 'production_slot', 'song_stem', 'chart_entry'],
    ['session', 'genre_session'],
]
assert sorted(t for c in LAYOUT for t in c) == sorted(tables)
LEGEND_FULL = ('선 = 외래키 · 한 테이블에서 나가는 선은 줄기 하나에서 가지로 갈라진다 (색 = 출발한 테이블) · '
               '줄기 쪽 ┼┼ = 하나 · 가지 끝: 까마귀발 = 여럿, ┼ = 하나, ○ = 없을 수도 있음')
spec = {
    'font': FONT,
    'label': '<' + block([('<font point-size="34"><b>음악 타이쿤 전체 ERD</b></font>', '음악 타이쿤 전체 ERD', 34),
                          (f'<font point-size="18" color="#57606A">{LEGEND}</font>', LEGEND, 18),
                          (f'<font point-size="18" color="#57606A">{LEGEND_FULL}</font>', LEGEND_FULL, 18)]) + '>',
    'grid': GRID,
    'layout': LAYOUT,
    'blocks': {code: {'title': title, 'fill': fill, 'strong': strong, 'cols': COLS[code]} for code, title, ts, fill, strong in DOMAINS},
    'nodes': {t: table_label(t) for t in tables},
    'edges': [{'t': t, 'c': c, 'ref': ref, 'rc': rc, 'tail': tail, 'head': head, 'color': PCOLOR[ref],
               'tl': CARD[head], 'hl': CARD[tail]} for t, c, ref, rc, tail, head in EDGES],
}
json.dump(spec, open(os.path.join(OUT, 'full.json'), 'w', encoding='utf-8'), ensure_ascii=False)

# ---------- per domain ----------
for code, title, ts, fill, strong in DOMAINS:
    sub = '점선 상자: 다른 도메인의 테이블 · ' + LEGEND_SHORT
    g = [HEAD, '  label=<' + block([(f'<font point-size="26" color="{strong}"><b>{title}</b></font>', title, 26), (f'<font point-size="15" color="#57606A">{sub}</font>', sub, 15)]) + '>; labelloc=t; labeljust=l;']
    ext = set()
    es = []
    for e in EDGES:
        t, c, ref, rc, tail, head = e
        if t in ts or ref in ts:
            for x in (t, ref):
                if x not in ts: ext.add(x)
            es.append(e)
    for t in ts:
        g.append(f'  "{t}" [label={table_label(t)}];')
    for x in sorted(ext):
        g.append(f'  "{x}" [label={ghost_label(x)}];')
    for t, c, ref, rc, tail, head in es:
        a = f'"{t}":"{c}"' if t in ts else f'"{t}"'
        b = f'"{ref}":"{rc}"' if ref in ts else f'"{ref}"'
        color = strong if (t in ts and ref in ts) else '#AFB8C1'
        g.append(f'  {b} -> {a} [arrowtail={head}, arrowhead={tail}, color="{color}"];')
    g.append('}')
    write(code, '\n'.join(g))

# ---------- domain map ----------
cnt = collections.Counter()
for t, c, ref, rc, tail, head in EDGES:
    a, b = DOM_OF[ref][0], DOM_OF[t][0]
    if a != b: cnt[(a, b)] += 1
g = [f'''digraph MAP {{
  graph [rankdir=LR, bgcolor="#FFFFFF", fontname="{FONT}", nodesep=0.6, ranksep=1.3, pad=0.5];
  node [shape=plain, fontname="{FONT}"];
  edge [color="#6E7781", penwidth=1.6, fontname="{FONT}", fontsize=12, fontcolor="#57606A"];
  label=<''' + block([('<font point-size="26"><b>도메인 지도</b></font>', '도메인 지도', 26), ('<font point-size="15" color="#57606A">화살표: 참조되는 테이블이 있는 쪽 → 참조하는 쪽 · 숫자: 외래키 수</font>', '화살표: 참조되는 테이블이 있는 쪽 → 참조하는 쪽 · 숫자: 외래키 수', 15)]) + '''>; labelloc=t; labeljust=l;''']
for code, title, ts, fill, strong in DOMAINS:
    mw = int(max([tw(title, 18)] + [tw(t, 13) + tw(KO[t], 13) + 16 for t in ts]) + 24)
    lines = ''.join(f'<tr><td align="left" width="{mw}"><font point-size="13">{t}&#160;&#160;&#160;<font color="#57606A">{KO[t]}</font></font></td></tr>' for t in ts)
    g.append(f'  "{code}" [label=<<table border="2" color="{strong}" cellborder="0" cellpadding="5" bgcolor="{fill}" style="rounded">'
             f'<tr><td align="left"><font point-size="18" color="{strong}"><b>{title}</b></font></td></tr>{lines}</table>>];')
for (a, b), n in sorted(cnt.items()):
    g.append(f'  "{a}" -> "{b}" [label="{n}"];')
g.append('}')
write('00-domain-map', '\n'.join(g))
print(len(tables), 'tables', len(EDGES), 'fks')
