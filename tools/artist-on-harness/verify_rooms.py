"""Pixel checks for lossless facility captures. Run verify_rooms.py RUN ROOM.

RUN/pixels/ROOM/result.json contains screen xy coordinates from the upper
left. Source bounds below use the 1672x941 painting, right/bottom exclusive.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image


SIZES = {"native": (1672,941), "wide": (1460,720), "small": (730,360)}
VISIBLE, SUPPORT = 12, 4
# Independent anatomy landmarks from the Band and Beat illustrations.
# Per performer: eye envelope, iris, brow, mouth, ear/hair, gesture envelopes,
# and the primary finger/prop motion probe. The singer and reader in the
# recording booth can also articulate their mouths during a gesture.
ROOMS = {
    "Recording": [
        ((201,294,277,342),(212,310,242,338),(248,281,264,291),(242,335,259,347),(181,284,207,304),
         [(133,310,203,411),(230,325,272,356)],(151,334,187,385)),
        ((576,435,633,480),(587,443,622,471),(603,422,622,430),(604,480,614,486),(544,454,565,476),
         [(524,494,744,650)],(629,577,723,618)),
        ((1041,335,1122,373),(1053,347,1082,370),(1096,323,1110,329),(1086,373,1098,380),(1015,341,1032,365),
         [(999,398,1119,499),(1070,364,1117,392)],(1052,419,1095,473)),
        ((1393,400,1464,445),(1415,412,1447,438),(1421,389,1439,398),(1403,444,1417,450),(1472,354,1502,392),
         [(1458,405,1553,540),(1320,516,1390,600)],(1484,426,1528,504)),
    ],
    "Workshop": [
        ((566,224,640,267),(578,240,606,261),(614,216,627,222),(607,261,620,267),(552,256,566,267),
         [(500,295,688,385)],(562,321,627,361)),
        ((303,454,361,500),(318,466,353,491),(344,443,355,448),(334,500,345,505),(277,467,298,486),
         [(245,515,415,636)],(311,537,385,576)),
        ((978,241,1055,277),(1015,248,1040,271),(1021,235,1036,241),(1000,271,1014,277),(1049,263,1061,277),
         [(888,284,1104,393)],(905,322,994,365)),
        ((1341,443,1412,488),(1359,454,1393,477),(1356,430,1376,438),(1354,482,1370,488),(1417,460,1436,478),
         [(1236,478,1438,640)],(1260,493,1342,555)),
    ],
    "Lounge": [
        ((300,332,393,391),(313,353,344,386),(351,320,364,327),(348,383,363,390),(273,389,292,404),
         [(225,372,467,565)],(322,399,408,511)),
        ((580,380,689,432),(599,390,636,413),(618,370,637,377),(624,425,640,430),(572,382,587,402),
         [(516,428,755,586)],(565,454,622,536)),
        ((912,376,1007,443),(929,398,957,432),(958,362,972,369),(966,426,977,433),(901,440,917,452),
         [(858,452,1035,586)],(936,508,1012,556)),
        ((1340,328,1427,377),(1373,336,1400,359),(1364,317,1384,324),(1379,368,1390,375),(1432,323,1446,344),
         [(1233,350,1420,485)],(1267,368,1336,431)),
    ],
    "Office": [
        ((431,332,521,386),(450,345,479,379),(492,320,503,326),(484,373,499,382),(418,375,435,389),
         [(393,395,576,523)],(445,438,487,494)),
        ((220,425,285,467),(245,434,276,459),(267,414,282,420),(258,466,269,473),(204,434,220,452),
         [(196,479,340,598)],(229,505,315,572)),
        ((1115,363,1213,410),(1163,372,1200,403),(1179,358,1194,365),(1148,401,1161,409),(1211,400,1227,415),
         [(1090,419,1256,564)],(1125,454,1178,521)),
        ((1368,394,1449,437),(1392,402,1425,430),(1396,383,1410,390),(1383,434,1396,440),(1447,425,1463,441),
         [(1300,450,1484,585)],(1380,493,1453,554)),
    ],
}
PROPS = {
    "Recording": {"popFilter":(279,329,300,389), "mic":(311,338,335,412),
                  "meters":(713,528,736,571), "screen":(730,434,822,486),
                  "micStand":(1130,510,1140,630), "tabletRim":(1370,517,1394,524)},
    "Workshop": {"laptop":(699,317,755,348), "mug":(477,573,503,601),
                 "knobs":(904,366,945,378), "lamp":(1192,460,1230,486)},
    "Lounge": {"couch":(459,449,489,512), "cushion":(759,486,788,548),
               "recordHub":(1210,438,1237,453), "stool":(838,544,859,578)},
    "Office": {"books":(460,537,545,578), "mug":(546,493,573,520),
               "deskLamp":(779,424,841,447), "cup":(1258,541,1280,566)},
}


def read(path, size):
    with Image.open(path) as image:
        if image.size != size or image.mode != "RGB" or image.format != "PNG":
            raise ValueError(f"Expected {size} RGB PNG at {path}")
        return np.asarray(image)


def delta(a,b):
    d = np.abs(np.subtract(a[...,0],b[...,0],dtype=np.int16))
    for k in (1,2):
        np.maximum(d,np.abs(np.subtract(a[...,k],b[...,k],dtype=np.int16)),out=d)
    return d


def projection(size):
    w,h = size
    scale = min(w/1672,h/847)
    x = 836+(np.arange(w)+.5-w/2)/scale
    y = 470.5+(np.arange(h)+.5-h/2)/scale
    def region(bounds):
        x0,y0,x1,y1 = bounds
        return np.s_[int(np.searchsorted(y,y0)):int(np.searchsorted(y,y1)),
                     int(np.searchsorted(x,x0)):int(np.searchsorted(x,x1))]
    return region,scale,x[None,:],y[:,None]


def stats(d, offset=(0,0)):
    y,x = np.unravel_index(d.argmax(),d.shape)
    return {"pixels":int(np.count_nonzero(d)), "at12":int((d>=VISIBLE).sum()),
            "max":int(d[y,x]), "xy":[int(x)+offset[0],int(y)+offset[1]]}


def isolated_points(d, active, offset):
    # An isolated dot or tiny island has at most 9 supported pixels in its
    # 11x11 neighborhood. Include the faint antialias fringe at delta 4.
    y,x = np.nonzero(d>=VISIBLE)
    if not len(x):
        return None
    t = np.pad(active, ((6,5),(6,5))).cumsum(0,dtype=np.int32).cumsum(1,dtype=np.int32)
    n = t[y+11,x+11]-t[y+11,x]-t[y,x+11]+t[y,x]
    sparse = np.flatnonzero(n<=9)
    if not len(sparse):
        return None
    i = sparse[d[y[sparse],x[sparse]].argmax()]
    return {"pixels":len(sparse), "max":int(d[y[i],x[i]]), "support":int(n[i]),
            "xy":[int(x[i])+offset[0],int(y[i])+offset[1]]}


def isolation(folder,room,name):
    size = SIZES[name]
    region,scale,_,_ = projection(size)
    base = read(folder/name/"base.png",size)
    owners = np.zeros(base.shape[:2],dtype=np.uint8)
    failures, results = [], {}
    for i,(eyes,iris,brow,mouth,ear,hands,fingers) in enumerate(ROOMS[room]):
        for blink in (True,False):
            label = ("blink" if blink else "hand")+str(i)
            d = delta(read(folder/name/(label+".png"),size),base)
            allowed = np.zeros_like(owners,dtype=bool)
            for box in ([eyes] if blink else hands):
                allowed[region(box)] = True
            controls = dict(PROPS[room],brow=brow,ear=ear)
            if blink or not ((room=="Recording" and i in (0,2)) or (room=="Lounge" and i==0)):
                controls["mouth"] = mouth
            if blink:
                controls["fingers"] = fingers
            else:
                controls["iris"] = iris
            # The same clock emits steam at a different position when the
            # mug rises. Keep those pixels separate from the dry gesture.
            steam = np.zeros_like(allowed)
            if room=="Lounge" and label=="hand0":
                for box in ((342,331,386,403),(352,391,396,463)):
                    steam[region(box)] = True
            effects = int(np.count_nonzero(d[steam]))
            d[steam] = 0
            owners += d>0
            report = stats(d)
            protected = {}
            for key,box in controls.items():
                loc = region(box)
                if d[loc].any():
                    protected[key] = stats(d[loc],(loc[1].start,loc[0].start))
            probe = region(iris if blink else fingers)
            activity = int((d[probe]>=VISIBLE).sum())
            minimum = max(2,int(np.ceil((25 if blink else 50)*scale**2)))
            dust = isolated_points(d,d>=SUPPORT,(0,0))
            d[allowed] = 0
            spill = stats(d) if d.any() else None
            report.update(activity=activity, minimum=minimum, protected=protected, dust=dust,
                          spill=spill, steamPixels=effects)
            results[label] = report
            for reason, bad in (("inactive",activity<minimum),("protected",protected),
                                ("spill",spill),("dust",dust)):
                if bad:
                    failures.append(label+"."+reason)
    overlaps = stats(owners*(owners>1)) if (owners>1).any() else None
    if overlaps:
        failures.append("overlap")
    return {"failures":failures, "overlap":overlaps, "poses":results}


def performance(folder, room):
    size = SIZES["wide"]
    region,_,x,y = projection(size)
    # Exclude only autonomous effects from the temporal test. The fixed-
    # clock isolation comparisons above still cover these parts of the room.
    w = x-1236
    effects = (w>0) & (y<292+.356*w) & (y>5+.23*w)
    extras = {
        "Recording":[(730,435,823,488),(213,109,279,133)],
        "Workshop":[(470,496,514,568)],
        "Office":[],
        "Lounge":[(1215,439,1253,453),(342,331,386,403),(352,391,396,463)],
    }
    for box in extras[room]:
        effects[region(box)] = True
    flashes, supported, motion = [],0,[0,0,0]
    for f in range(60):
        c = read(folder/"frames"/f"{f:03}.png",size)
        if f%20 == 0:
            b = c
            continue
        bc = delta(b,c)
        if np.count_nonzero((bc>=VISIBLE)&~effects)>=10:
            motion[f//20] += 1
        if f%20 >= 2:
            excursion = np.minimum(ab,bc)
            excursion[effects | (delta(a,c)>3)] = 0
            event = isolated_points(excursion,np.maximum(ab,bc)>=SUPPORT,(0,0))
            supported += int((excursion>=VISIBLE).sum())
            if event:
                supported -= event["pixels"]
                flashes.append(dict(frame=f-1, **event))
        a,b,ab = b,c,bc
    failures = []
    if flashes:
        failures.append("sparse flashes")
    if min(motion)==0:
        failures.append("static level")
    return {"failures":failures, "triples":54, "flashes":flashes,
            "shapeSupportedReturns":supported, "activePairsPerLevel":motion}


def solo_controls(folder):
    # Four combinations per musician: rest, blink only, hand only, both.
    result = {"failures":[]}
    for name,size in SIZES.items():
        region,_,_,_=projection(size)
        for player in range(1,4):
            label = name+str(player)
            a,b,c,d = [read(folder/name/f"solo{player}-{i}.png",size) for i in range(4)]
            eyes,hand = delta(a,b),delta(a,c)
            combined = np.where((eyes>0)[...,None], b, c)
            metrics = {"overlap":int(((eyes>0)&(hand>0)).sum()),"composition":int(delta(combined,d).max())}
            for part,x,box in (("blink",eyes,(1178,408,1330,490)),("hand",hand,(1110,465,1390,619))):
                count=int((x>=VISIBLE).sum())
                sparse=isolated_points(x,x>=SUPPORT,(0,0))
                x[region(box)]=0
                metrics[part]=dict(activity=count,dust=sparse,spill=int((x>0).sum()))
                if sparse or count<6 or x.any():
                    result["failures"].append(label+"."+part)
            if metrics["overlap"] or metrics["composition"]:
                result["failures"].append(label+".combined")
            result[label]=metrics
    return result


def office_staff(folder):
    # Independent clock samples from the actual shader. Isolate the meeting
    # area so that animated rain to the right never masks a failed gesture.
    controls = [("nod",(598,232,796,420)), ("pen",(619,421,728,547)),
                ("eyelids",(881,243,971,303)), ("page",(821,329,1004,447))]
    result = {"failures":[]}
    for name,size in SIZES.items():
        region,_,_,_=projection(size)
        images = [read(folder/name/f"staff{i}.png",size) for i in range(5)]
        focus = region((575,177,1062,606))
        owners = np.zeros(images[0].shape[:2],dtype=bool)
        for i,(label,box) in enumerate(controls,1):
            d = delta(images[0], images[i])
            cut = np.zeros_like(d)
            cut[focus] = d[focus]
            count = int((cut>=VISIBLE).sum())
            sparse = isolated_points(cut,cut>=SUPPORT,(0,0))
            overlap = int(((cut>0)&owners).sum())
            owners |= cut>0
            cut[region(box)]=0
            key = f"{name}.{label}"
            result[key] = dict(activity=count, dust=sparse, overlap=overlap, spill=int((cut>0).sum()))
            if sparse or count<6 or cut.any() or overlap:
                result["failures"].append(key)
    return result


def office_composition(folder):
    # Empty room, seated manager, nod and pen use identical projection.
    result = {"failures":[]}
    for name,size in SIZES.items():
        region,_,_,_=projection(size)
        empty,manager,nod,writing=[read(folder/name/f"manager{i}.png",size) for i in range(4)]
        full=read(folder/name/"staff0.png",size)
        sheet=read(folder/name/"staff4.png",size)
        fixtures={
            "lampCorner":(empty,manager,(211,465,451,556)),
            "wall":(empty,manager,(578,307,604,441)),
            "floor":(empty,manager,(580,658,614,779)),
            "skirting":(empty,manager,(795,756,848,801)),
            "front":(empty,full,(295,596,1294,625)),
            "bun":(manager,nod,(638,245,698,277)),
            "book":(manager,writing,(653,535,757,548)),
            "lampBase":(manager,writing,(792,529,870,571)),
            "shade":(full,sheet,(783,418,864,451))
        }
        for key,(a,b,bounds) in fixtures.items():
            loc=region(bounds)
            d=delta(a[loc],b[loc])
            result[name+"."+key]=stats(d)
            if d.any():
                result["failures"].append(name+"."+key)
        if name=="native":
            # Follow the long rear rim from the left lamp to the first chair.
            # Every column must transition from dark floor to bright oak near y=502.
            edge=[]
            for x in (308,323,338,353,368,383,398,413,428,443):
                channel=empty[495:527,x:x+4,0].astype(float).mean(axis=1)
                edge.append(496+int(np.argmax(np.diff(channel))))
            result["rearEdgeY"]=edge
            if min(edge)<498 or max(edge)>505:
                result["failures"].append("rearEdgeY")
    return result


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("run", type=Path)
    cli.add_argument("room",choices=ROOMS)
    args = cli.parse_args()
    folder = args.run/"pixels"/args.room
    report = {s:isolation(folder,args.room,s) for s in SIZES}
    report["performance"] = performance(folder,args.room)
    if args.room=="Office":
        report["staff"]=office_staff(folder)
        report["composition"]=office_composition(folder)
    if args.room=="Recording":
        report["solo"]=solo_controls(folder)
    ok = not any(r["failures"] for r in report.values())
    for name,row in report.items():
        print(name, ", ".join(row["failures"]) or "PASS")
    report.update({"pass":ok,"room":args.room})
    (folder/"result.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print("PASS" if ok else "FAIL",folder)
    raise SystemExit(0 if ok else 1)


if __name__ == "__main__":
    main()
