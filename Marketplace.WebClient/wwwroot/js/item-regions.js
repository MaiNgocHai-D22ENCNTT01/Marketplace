/* Pure image geometry, shared by the browser and the offline regression tests. */
const itemRegions = (() => {
    function split(w, h, vertical = w >= h, fraction = .5) {
        const cut = Math.round((vertical ? w : h) * fraction);
        return vertical ? [[0, 0, cut, h], [cut, 0, w - cut, h]]
                        : [[0, 0, w, cut], [0, cut, w, h - cut]];
    }

    // Find a substantial strip of empty background between two foreground masses.
    // This also covers catalog items outside the detector's object vocabulary.
    function separate(data, w, h) {
        const border = [[], [], []];
        for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
            if (x && y && x < w - 1 && y < h - 1) continue;
            for (let k = 0; k < 3; k++) border[k].push(data[(y * w + x) * 4 + k]);
        }
        const background = border.map(c => c.sort((a,b) => a-b)[c.length >> 1]);
        const cols = new Uint32Array(w), rows = new Uint32Array(h);
        let total = 0;
        for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
            const i = (y * w + x) * 4;
            if (Math.max(Math.abs(data[i] - background[0]), Math.abs(data[i+1] - background[1]),
                Math.abs(data[i+2] - background[2])) < 32) continue;
            cols[x]++; rows[y]++; total++;
        }
        if (total < w*h*.015 || total > w*h*.8) return [];
        let best = 0, result = [];
        for (const line of [cols, rows]) {
            const n = line.length, tolerance = (line === cols ? h : w) * .015;
            let mass = 0, start = -1;
            for (let i = 0; i < n; i++) {
                if (line[i] <= tolerance) {
                    if (start < 0) start = i;
                } else if (start >= 0) {
                    const balance = Math.min(mass, total - mass) / total;
                    const gap = (i - start) / n, fraction = (i + start) / (2*n);
                    const score = gap * Math.sqrt(balance);
                    if (gap >= .035 && balance > .075 && fraction > .15 && fraction < .85 && score > best) {
                        best = score;
                        result = split(w, h, line === cols, fraction);
                    }
                    start = -1;
                }
                mass += line[i];
            }
        }
        return result;
    }

    function boxes(detections, w, h) {
        const result = [];
        for (const {bbox: [x,y,bw,bh], score, class: label} of detections.sort((a,b) => b.score-a.score)) {
            if (label === 'person' || score < .38 || bw*bh < w*h*.008 || Math.min(bw,bh) < 10) continue;
            const pad = .1 * Math.max(bw,bh);
            const left = Math.max(0,x-pad), top = Math.max(0,y-pad);
            const width = Math.min(w,x+bw+pad)-left, height = Math.min(h,y+bh+pad)-top;
            if (result.some(([a,b,c,d]) => {
                const overlap = Math.max(0,Math.min(a+c,left+width)-Math.max(a,left)) *
                                Math.max(0,Math.min(b+d,top+height)-Math.max(b,top));
                return overlap > .65*Math.min(c*d,width*height);
            })) continue;
            result.push([left,top,width,height]);
            if (result.length === 4) break;
        }
        return result.sort((a,b) => Math.abs(a[1]-b[1]) > h*.35 ? a[1]-b[1] : a[0]-b[0]);
    }
    return {split, separate, boxes};
})();
if (typeof module !== 'undefined') module.exports = itemRegions;
