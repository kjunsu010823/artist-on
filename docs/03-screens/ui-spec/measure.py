"""시안에 번호를 찍어 images/에 저장하고, 위치와 크기를 measure.json에 적는다.
사용: python measure.py [시안 이름 ...]   (Chrome, Pillow 필요)"""
import io, json, pathlib, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor
from urllib.parse import quote
from PIL import Image
from data import SCREENS, HUD_IN

here = pathlib.Path(__file__).resolve().parent
mock = (here.parent / "ui-redesign/src/mock.html").as_uri()
out = here / "images"; out.mkdir(exist_ok=True)
chrome = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
SIZE = {"L": (1413, 652), "P": (652, 1413)}

def jobs():
    yield "hud", "board", [i[1] for i in HUD_IN]
    for s in SCREENS:
        yield s["mock"], s["mock"], [i[1] for i in s["items"]]
        for v in s.get("variants", []):
            yield v["mock"], v["mock"], [i[1] for i in v["items"]]

def run(job):
    (name, screen, locs), p = job
    w, h = SIZE[p]
    url = f"{mock}?s={screen}&p={int(p == 'P')}#spec={quote(json.dumps(locs, ensure_ascii=False))}"
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as t:
        png = pathlib.Path(t) / "a.png"
        base = [chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                f"--window-size={w},{h}", "--force-device-scale-factor=1.15", "--virtual-time-budget=8000"]
        # 같은 화면을 두 번 연다: 그림 한 번, 잰 값 한 번
        subprocess.run(base + [f"--user-data-dir={t}/u", f"--screenshot={png}", url], capture_output=True, timeout=120)
        dom = subprocess.run(base + [f"--user-data-dir={t}/v", "--dump-dom", url], capture_output=True, timeout=120).stdout.decode("utf8")
        Image.open(png).convert("RGB").save(out / f"{name}-{p}.jpg", quality=74, optimize=True, progressive=True)
    found = re.search(r'id="measure">(.*?)</script>', dom, re.S)
    return f"{name}-{p}", json.loads(found[1]) if found else None

if __name__ == "__main__":
    file = here / "measure.json"
    data = json.loads(file.read_text("utf8")) if file.exists() else {}
    want = sys.argv[1:]
    todo = [(j, p) for j in jobs() if not want or j[0] in want for p in SIZE]
    with ThreadPoolExecutor(6) as pool:
        data.update(pool.map(run, todo))
    file.write_text(json.dumps(data, ensure_ascii=False, indent=0, separators=(",", ":")), "utf8")
    names = {j[0]: j[2] for j in jobs()}
    for key, rows in sorted(data.items()):
        n = key[:-2]
        if n not in names: continue
        if rows is None: print("실패", key); continue
        for loc, row in zip(names[n], rows):
            if row is None: print("못 찾음", key, loc)
