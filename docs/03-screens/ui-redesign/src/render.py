"""시안 HTML을 이미지로 뽑는다. 사용: python render.py [화면 이름 ...]  (Chrome, Pillow 필요)"""
import subprocess, sys, pathlib, tempfile
from PIL import Image
here = pathlib.Path(__file__).resolve().parent
out = here.parent / "images"; out.mkdir(exist_ok=True)
chrome = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
ORDER = ["login","board","boardEmpty","picker","progress","done","result","reward","ending","showcase","settings","summary",
         "hub","room","tutorial","recruit","training","gig","roster","facilities","auction","mail","notification","toast","system",
         "name","failed","short","cancel","rewardCover","lockedSong","linked","loading","error",
         "goal","office","practice","lounge","firstRecruit","contract","bid","auctionClosed","mailEmpty"]
for name in sys.argv[1:] or ORDER:
    for p, (w, h) in {"L": (1413, 652), "P": (652, 1413)}.items():
        if name == "system":
            if p == "P": continue
            h = 1290
        with tempfile.TemporaryDirectory() as t:
            png = pathlib.Path(t) / "a.png"
            subprocess.run([chrome, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--allow-file-access-from-files",
                f"--user-data-dir={t}/u", f"--screenshot={png}", f"--window-size={w},{h}", "--force-device-scale-factor=1.2",
                "--virtual-time-budget=6000", f"{(here/'mock.html').as_uri()}?s={name}&p={int(p=='P')}"],
                capture_output=True, timeout=90)
            Image.open(png).convert("RGB").save(out / f"{name}-{p}.jpg", quality=86, optimize=True)
    print(name, flush=True)
