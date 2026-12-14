"""icons.js의 선 아이콘을 흰색 투명 PNG 128×128로 뽑는다. Unity에서는 Image.color로 색을 입힌다."""
import json, re, pathlib, subprocess, tempfile
from PIL import Image
here = pathlib.Path(__file__).resolve().parent
icons = json.loads(re.search(r"\{.*\}", (here / "icons.js").read_text("utf8"), re.S).group())
out = here.parent / "icons"; out.mkdir(exist_ok=True)
S, C = 128, 8
html = "<style>body{margin:0;width:%dpx;font-size:0}svg{display:inline-block;padding:8px;box-sizing:border-box}</style>" % (S * C) + "".join(
    f'<svg width="{S}" height="{S}" viewBox="0 0 24 24" fill="none" stroke="#fff" color="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">{v}</svg>' for v in icons.values())
with tempfile.TemporaryDirectory() as t:
    t = pathlib.Path(t); (t / "i.html").write_text(html, "utf8")
    subprocess.run([r"C:\Program Files\Google\Chrome\Application\chrome.exe", "--headless=new", "--disable-gpu", "--hide-scrollbars", f"--user-data-dir={t}/u",
        "--default-background-color=00000000", f"--window-size={S*C},{S*((len(icons)+C-1)//C)}", f"--screenshot={t/'i.png'}", (t / "i.html").as_uri()], capture_output=True, timeout=60)
    sheet = Image.open(t / "i.png").convert("RGBA")
for i, n in enumerate(icons):
    sheet.crop((i % C * S, i // C * S, (i % C + 1) * S, (i // C + 1) * S)).save(out / f"ic_{n}.png", optimize=True)
