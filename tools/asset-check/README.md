# 음원 · 영상 검사와 임시 음원

```bash
python tools/asset-check/check.py               # 진짜 · 임시 · 없는 파일 수와 목록
python tools/asset-check/make_placeholders.py   # 없는 스템 · 짧은 곡 믹스를 임시로 합성
```

- 임시 음원: 22.05kHz 모노 WAV, 장르 BPM에 맞춘 4마디 루프(발라드 72 E♭장조, R&B 90 F단조). 단계 1은 음을 덜 치고 박자 · 음정이 살짝 어긋난 소리, 단계 2는 전부 친 소리
- 진짜 파일로 바꾸기: 같은 폴더 · 같은 이름으로 `.ogg`(또는 `.mp3` · `.wav`)를 넣고 `make_placeholders.py`를 다시 돌리면 그 자리의 임시 `.wav`가 지워진다. 임시 `.wav`를 진짜 파일로 덮어써도 된다
- 어떤 파일이 임시인지는 `placeholders.txt`(경로와 해시)로 판단한다. 직접 고치지 않는다
