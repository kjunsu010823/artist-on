#ifndef ARTIST_ON_RAIN_STUDIO_PLAYERS
#define ARTIST_ON_RAIN_STUDIO_PLAYERS

// Work in the painter's 512px cells, +Y down. The room shader owns lighting,
// placement, floor shadows and the hand-off between takes.
half4 spPaint(float2 p, float column, float row)
{
    float2 uv = (clamp(p, .5, 511.5) + 512. * float2(column, row)) / float2(1536., 1024.);
    float2 pixel = (_View.w / .91) / float2(1536., 1024.);
    return tex2Dgrad(_StudioPlayers, float2(uv.x, 1. - uv.y), float2(pixel.x,0.), float2(0.,pixel.y));
}

float spWindow(float2 p, float4 bounds, float feather)
{
    float2 d = min(p - bounds.xy, bounds.zw - p);
    return smoothstep(0., feather, min(d.x, d.y));
}

float spBlink(float time, float period)
{
    float t = frac(time / period) * period;
    return smoothstep(.0, .036, t) * (1. - smoothstep(.115, .168, t));
}

// Inverse motion. Blend along the collar and upper back, leaving the
// silhouette and the features of the head on exactly the same transform.
float2 spNod(float2 q, float2 neck, float tilt, float2 lift)
{
    float2 d = q - neck - lift;
    float s, c;
    sincos(tilt, s, c);
    return neck + float2(c * d.x + s * d.y, c * d.y - s * d.x);
}

float spPress(float dt)
{
    return smoothstep(-.18, -.008, dt) * (1. - smoothstep(.09, .30, dt));
}

half4 studioSage(float2 q)
{
    float beat = _Clock.x;
    float breath = sin(1.82 * _View.y + .3);
    float sway = sin(1.57079633 * beat - .5);
    float down = cos(3.14159265 * beat - .28);
    float energy = .73 + .27 * saturate(_Clock.y);
    float2 chest = float2(1.45 * sway, 1.24 * breath + .78 * down);
    float2 p = q - chest * (1. - smoothstep(206., 320., q.y))
                        * (1. - smoothstep(252., 295., q.x));
    float2 head = spNod(q, float2(238., 190.), (.019 * down + .011 * sway) * energy,
                         chest + float2(.94 * sway, 1.53 * down));
    float collar = 184. + 65. * (1. - smoothstep(145., 221., q.x));
    p = lerp(p, head, 1. - smoothstep(collar, collar + 28., q.y));

    // Two independent parts of the eight-beat phrase. The pickup goes into
    // the note, then the fingertips relax in sequence across the keyboard.
    float note = floor(beat + .20);
    float dt = beat - note;
    float lead = (note == 3. || note == 5.) ? 0. : spPress(dt);
    lead = max(lead, max(spPress(beat - 2.5), spPress(beat - 5.5)));
    float bass = spPress(2. * frac((beat + .20) * .5) - .20);
    float roll = sin(3.14159265 * beat + .6);
    float2 nearHand = float2(1.50 * sway + .87 * roll,
                             -2.45 + 3.18 * lead + .58 * roll);
    float2 farHand = float2(-1.38 * sway, -2.70 + 3.52 * bass - .53 * down);
    float reach = smoothstep(206., 305., q.x);
    float farSide = smoothstep(278., 319., q.x) *
                    (1. - smoothstep(253., 265., q.y - .04 * (q.x - 307.)));
    float2 hands = lerp(nearHand, farHand, farSide);
    float ripple = sin(6.28318531 * beat - .32 * (q.x - 310.));
    hands.y += smoothstep(303., 330., q.x) * smoothstep(243., 254., q.y) * .78 * ripple * (1. - .7 * lerp(lead, bass, farSide));
    // Fade out along the two diagonal contact lines before the keybed.
    float edge = lerp(284.5, 262., farSide);
    float sleeve = smoothstep(201., 241., q.y) *
                   (1. - smoothstep(edge - 3., edge + 7., q.y)) *
                   (1. - smoothstep(603., 619., q.x + q.y)) *
                   (1. - smoothstep(355., 364., q.x));
    p -= hands * (reach * sleeve * energy);

    half4 art = spPaint(p, 0., 0.);
    float lid = spBlink(_View.y + 1.17, 3.95) * spWindow(p, float4(265., 131., 310., 165.), 5.);
    if (lid > 0.)
        art = lerp(art, spPaint(p + float2(2., 4.), 0., 1.), lid);
    return art;
}

// Wrist lift follows the same hit, rebound, relax and preparation timings
// as the small kit in BandGear. A short contact plateau keeps the tip down.
float spRebound(float t, float cycle, bool fast)
{
    float remaining = cycle - t;
    float rebound = smoothstep(.018, fast ? .133 : .194, t);
    float relax = fast ? smoothstep(.14, .245, t) : smoothstep(.23, .89, t);
    float ready = 1. - (fast ? smoothstep(.14, .26, remaining) : smoothstep(.22, .85, remaining));
    float drop = smoothstep(.012, fast ? .14 : .22, remaining);
    return lerp(.86 * rebound - (fast ? .17 : .33) * relax, 1., ready) * drop;
}

// Straight-alpha source-over, including where the painted rod crosses the
// empty space between the artist and the drum pads.
half4 spRodOver(half4 under, half4 rod, float coverage)
{
    half a = rod.a * saturate(coverage);
    half b = under.a * (1.h - a);
    return half4((rod.rgb * a + under.rgb * b) / max(a + b, .0001h), a + b);
}

half4 studioPlum(float2 q)
{
    float beat = _Clock.x;
    float drive = .80 + .20 * saturate(_Clock.y);
    float treble = .5 * frac(beat * 2.);
    float snare = 2. * frac((beat - 1.) * .5);
    float high = spRebound(treble, .5, true) * drive * (.87 + .13 * cos((beat + .125) * 6.28318531));
    float low = spRebound(snare, 2., false) * drive;
    float bar = 4. * frac(beat * .25);
    float change = beat < 4. ? 2.5 : 1.5;
    float hat = 1. - smoothstep(change + .036, change + .446, bar) + smoothstep(3.53, 3.94, bar);
    float2 farWrist = float2(4. * hat - high, 6. - 5. * hat - 6.4 * high);
    float2 nearWrist = float2(-1.55 * low, -6.2 * low);

    float down = cos(6.28318531 * beat - .39);
    float sway = sin(3.14159265 * beat - .66);
    float2 chest = float2(1.52 * sway, .93 * down + 1.15 * sin(1.76 * _View.y));
    float2 p = q - chest * (1. - smoothstep(185., 307., q.y))
                        * (1. - smoothstep(202., 240., q.x));
    float2 head = spNod(q, float2(181., 166.), .022 * down + .013 * sway,
                         chest + float2(.97 * sway, 1.5 * down));
    p = lerp(p, head, 1. - smoothstep(170., 198., q.y));

    // Continuous sleeve fields carry the cuffs with the hands. The elbow
    // receives only part of the lift and the drum hardware stays put.
    float front = smoothstep(231., 249., q.y);
    float arm = smoothstep(188., 209., q.y);
    float nearPull = smoothstep(113., 195., q.x) * (1. - smoothstep(221., 231., q.x))
                     * (1. - smoothstep(273., 295., q.y));
    float farPull = smoothstep(192., 254., q.x) * (1. - smoothstep(282., 290., q.x));
    p -= arm * lerp(farPull * farWrist, nearPull * nearWrist, front);

    float swing = .925 - .609 * hat - .53 * high;
    float2 grip = float2(275., 214.);
    // Both axes matter here. Plum's temple sits over the same X as the stick.
    float handTurn = spWindow(p, float4(236., 184., 293., 245.), 16.);
    p = lerp(p, spNod(p, grip, .33 * swing, float2(0., 0.)), handTurn);
    half4 art = spPaint(p, 1., 0.);
    float lid = spBlink(_View.y + .56, 3.46) *
        max(spWindow(p, float4(163., 117., 211., 148.), 5.),
            spWindow(p, float4(220., 105., 246., 137.), 4.));
    if (lid > 0.)
        art = lerp(art, spPaint(p + float2(0., 3.), 1., 1.), lid);

    // The atlas already contains the two painted shafts. Remove only their
    // exposed spans. The small occluded arc of the snare rim comes from
    // the adjacent unobstructed part of the same pad, in stationary space.
    if (p.x - p.y > 67. && p.x < 329. && abs(p.x + p.y - 488.) < 9.)
        art.a = 0.;
    float shaft = p.y - (266.7 + .170 * (p.x - 221.));
    if (p.x > 222.5 && p.x < 273. && abs(shaft) < 4.9)
    {
        float dx = max(0., 281. - q.x);
        float2 rim = float2(274. + .14 * (q.x - 246.), max(265., q.y - .0049 * dx * dx));
        art = spPaint(rim, 1., 0.);
        art.a *= smoothstep(235., 244., q.x);
    }

    // Rotate original ink around each moving grip. A narrow matte on the
    // nearer tip prevents the underlying pad from travelling with it.
    if (q.x > 269. && q.x < 352. && q.y > 139. && q.y < 241.)
    {
        float2 rod = spNod(q, grip, swing, farWrist);
        if (rod.x - rod.y > 60. && rod.x < 328. && abs(rod.x + rod.y - 488.6) < 7.6)
        {
            float matte = smoothstep(61., 67., rod.x - rod.y) *
                          (1. - smoothstep(5.2, 7.6, abs(rod.x + rod.y - 488.6)));
            art = spRodOver(art, spPaint(rod, 1., 0.), matte);
        }
    }
    if (q.x > 211. && q.x < 277. && q.y > 223. && q.y < 282.)
    {
        float2 rod = spNod(q, float2(220., 266.6), -.48 * low, nearWrist);
        float d = abs(rod.y - (266.7 + .170 * (rod.x - 221.)));
        if (rod.x > 217. && rod.x < 272. && d < 4.2)
        {
            float matte = smoothstep(217., 220., rod.x) * (1. - smoothstep(269., 272., rod.x));
            matte *= 1. - smoothstep(2.35, 3.95, d + .65 * smoothstep(250., 268., rod.x));
            art = spRodOver(art, spPaint(rod, 1., 0.), matte);
        }
    }
    return art;
}

#endif
