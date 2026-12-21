#!/usr/bin/env node
'use strict';

const { readFileSync } = require('node:fs');
const { spawnSync } = require('node:child_process');

const usage = 'node measure-sprite.cjs <image.png> [--rows 575,690,994] [--sample 650,672]';
const threshold = 128;

function options([file, ...args]) {
    if (!file || file.startsWith('--')) throw Error(usage);
    const rows = new Set(), samples = [];
    for (let i = 0; i < args.length; i += 2) {
        const flag = args[i], value = args[i + 1];
        if (flag !== '--rows' && flag !== '--sample') throw Error('Unknown option: ' + flag);
        if (!value || !/^\d+(,\d+)*$/.test(value))
            throw Error(flag + ' expects comma-separated nonnegative integer coordinates');
        const numbers = value.split(',').map(Number);
        if (!numbers.every(Number.isSafeInteger)) throw Error('Coordinate too large: ' + value);
        if (flag === '--rows') numbers.forEach(y => rows.add(y));
        else {
            if (numbers.length !== 2) throw Error('--sample requires one x,y pair. Repeat for more points.');
            samples.push(numbers);
        }
    }
    return { file, rows, samples };
}

// Palette and RGB PNGs may have a tRNS chunk instead of a dedicated alpha channel.
function pngAlpha(data) {
    if (data.length < 33 || data.toString('hex', 0, 8) !== '89504e470d0a1a0a' ||
        data.toString('ascii', 12, 16) !== 'IHDR' || data.readUInt32BE(8) !== 13)
        throw Error('Expected a PNG image');
    let alpha = data[25] === 4 || data[25] === 6;
    for (let offset = 33; offset + 12 <= data.length;) {
        const type = data.toString('ascii', offset + 4, offset + 8);
        offset += data.readUInt32BE(offset) + 12;
        if (offset > data.length) break;
        if (type === 'acTL') throw Error('Expected a single static PNG, not an APNG');
        if (type === 'tRNS') alpha = true;
        if (type === 'IEND') return alpha;
    }
    throw Error('Truncated PNG');
}

function run(program, args, input, maxBuffer) {
    const result = spawnSync(program, ['-v', 'error', ...args], {
        input, maxBuffer, windowsHide: true, timeout: 60000
    });
    if (result.error) throw result.error;
    if (result.status !== 0 || result.stderr.length)
        throw Error(program + ': ' + (result.stderr.toString().trim() || 'decode failed'));
    return result.stdout;
}

function measure({ file, rows, samples }) {
    const source = readFileSync(file);
    const hasAlpha = pngAlpha(source);
    // Both tools read the same bytes. No file paths are interpreted as URLs or input patterns.
    const probe = run('ffprobe', ['-show_entries', 'stream=codec_name,pix_fmt,width,height',
        '-of', 'json', '-i', 'pipe:0'], source, 65536);
    const stream = JSON.parse(probe).streams?.[0];
    if (stream?.codec_name !== 'png' || !stream.width || !stream.height)
        throw Error('Could not read PNG dimensions');
    const { width, height } = stream;
    for (const y of rows)
        if (y >= height) throw Error('Row ' + y + ' outside 0..' + (height - 1));
    for (const [x, y] of samples)
        if (x >= width || y >= height)
            throw Error('Sample ' + x + ',' + y + ' outside ' + width + 'x' + height);

    const byteCount = width * height * 4;
    const pixels = run('ffmpeg', ['-noautorotate', '-i', 'pipe:0', '-frames:v', '1',
        '-pix_fmt', 'rgba', '-f', 'rawvideo', 'pipe:1'], source, byteCount);
    if (pixels.length !== byteCount) throw Error('Incomplete RGBA frame');
    const index = (x, y) => 4 * (y * width + x);
    const transparent = (x, y) => pixels[index(x, y) + 3] === 0;
    const transparentCorners = {
        topLeft: transparent(0, 0), topRight: transparent(width - 1, 0),
        bottomLeft: transparent(0, height - 1), bottomRight: transparent(width - 1, height - 1)
    };
    let left = width, top = height, right = -1, bottom = -1, hasTransparency = false;
    const intervals = new Map();
    for (let y = 0; y < height; y++) {
        const runs = rows.has(y) ? [] : null;
        let start = -1;
        for (let x = 0; x < width; x++) {
            const alpha = pixels[index(x, y) + 3];
            if (alpha < 255) hasTransparency = true;
            if (alpha >= threshold) {
                if (start < 0) start = x;
                left = Math.min(left, x);
                right = Math.max(right, x);
                top = Math.min(top, y);
                bottom = y;
            } else if (start >= 0) {
                if (runs) runs.push([start, x - 1]);
                start = -1;
            }
        }
        if (runs) {
            if (start >= 0) runs.push([start, width - 1]);
            intervals.set(y, runs);
        }
    }
    return {
        file, format: stream.codec_name, pixelFormat: stream.pix_fmt, width, height,
        hasAlpha, hasTransparency, transparentCorners,
        origin: 'top-left (0,0)', alphaThreshold: threshold, inclusiveEndpoints: true,
        visibleBounds: right < 0 ? null : {
            left, top, right, bottom, width: right - left + 1, height: bottom - top + 1
        },
        rows: Array.from(rows, y => ({ y, intervals: intervals.get(y) })),
        samples: samples.map(([x, y]) => {
            const pos = index(x, y);
            const rgba = Array.from(pixels.subarray(pos, pos + 4));
            return { x, y, rgba, rgbHex: '#' + pixels.toString('hex', pos, pos + 3).toUpperCase() };
        })
    };
}

try {
    console.log(JSON.stringify(measure(options(process.argv.slice(2))), null, 2));
} catch (error) {
    console.error(JSON.stringify({ error: error.message }));
    process.exitCode = 1;
}
