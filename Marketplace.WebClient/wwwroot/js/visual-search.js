const visual = document.querySelector('#visual-dialog');
const fileInput = visual.querySelector('input[type=file]');
const zone = visual.querySelector('.drop-zone');
const busy = visual.querySelector('.analysis-state');
const submit = visual.querySelector('button:not([type=button])');
const editor = document.querySelector('#item-editor');
const canvas = document.querySelector('#item-preview');
const help = document.querySelector('#item-help');
const message = visual.querySelector('.upload-error');
const ctx = canvas.getContext('2d');
const source = document.createElement('canvas');
const original = source.getContext('2d', {willReadFrequently:true});
let boxes = [], automatic = [], version = 0, drawing = false, startPoint, worker, pending = false;
let splitVertical = true, cancelDetection;

function paint(draft) {
    ctx.drawImage(source,0,0);
    const unit = canvas.width / Math.max(180,canvas.clientWidth);
    ctx.lineWidth = 2.5*unit;
    ctx.font = 'bold ' + 14*unit + 'px Arial';
    (draft ? [...boxes,draft] : boxes).forEach(([x,y,w,h],i) => {
        ctx.strokeStyle = ctx.fillStyle = ['#5a35d4','#00766e','#ac4411','#a12264'][i];
        ctx.strokeRect(x,y,w,h);
        ctx.fillRect(x,y,23*unit,23*unit);
        ctx.fillStyle = 'white';
        ctx.fillText(i+1,x+7*unit,y+16*unit);
    });
}
function selectBoxes(next, manual=false) {
    boxes = next.slice();
    drawing = manual;
    startPoint = null;
    canvas.classList.toggle('drawing',manual);
    submit.disabled = !boxes.length || pending;
    document.querySelector('#undo-item').disabled = !boxes.length;
    document.querySelector('#draw-items').setAttribute('aria-pressed',String(manual));
    help.textContent = manual && boxes.length < 4 ? 'Drag a box around each item. Up to 4 boxes.'
        : boxes.length === 1 ? 'One area selected. Use Draw boxes to search individual items.'
        : boxes.length + ' items selected. Each gets its own results.';
    paint();
}
function detect(pixels, id) {
    return new Promise(resolve => {
        if (!window.Worker) return resolve([]);
        const detector = worker ??= new Worker('/js/item-detector.js');
        const stop = () => {
            detector.terminate();
            if (worker === detector) worker = null;
            finish([]);
        };
        const timer = setTimeout(stop, 12000);
        cancelDetection = stop;
        const finish = results => { clearTimeout(timer); cancelDetection = null; resolve(results); };
        detector.onmessage = event => {
            if (event.data.id === id) finish(event.data.results);
        };
        detector.onerror = stop;
        detector.postMessage({pixels, width:canvas.width,height:canvas.height,id},[pixels.buffer]);
    });
}
async function showPreview() {
    cancelDetection?.();
    const id = ++version;
    const file = fileInput.files[0];
    submit.disabled = true;
    editor.hidden = true;
    boxes = [];
    message.textContent = '';
    if (!file) return;
    try {
        if (!file.size || file.size > 10*1024*1024) throw Error('Choose an image up to 10 MiB.');
        if (!['image/jpeg','image/png','image/webp'].includes(file.type)) throw Error('Choose a JPG, PNG or WEBP image.');
        const image = await createImageBitmap(file);
        if (id !== version) { image.close(); return; }
        const scale = Math.min(1,1280/Math.max(image.width,image.height));
        canvas.width = source.width = Math.max(1,Math.round(image.width*scale));
        canvas.height = source.height = Math.max(1,Math.round(image.height*scale));
        const {width:w,height:h} = canvas;
        original.fillStyle = '#fff';
        original.fillRect(0,0,w,h);
        original.drawImage(image,0,0,w,h);
        image.close();
        editor.hidden = false;
        splitVertical = w >= h;
        const pixels = original.getImageData(0,0,w,h).data;
        const separated = itemRegions.separate(pixels,w,h);
        automatic = separated.length ? separated : [[0,0,w,h]];
        selectBoxes(automatic);
        help.textContent = 'Checking for individual items… You can adjust the boxes now.';
        let detections = [];
        try { detections = await detect(pixels,id); } catch { /* Keep the local segmentation. */ }
        if (id !== version || pending) return;
        const detected = itemRegions.boxes(detections,w,h);
        if (detected.length >= 2 || (!separated.length && detected.length === 1 && detected[0][2]*detected[0][3] < .65*w*h))
            automatic = detected;
        selectBoxes(automatic);
    } catch (error) {
        if (id === version) message.textContent = error instanceof DOMException ? 'Could not read the image.' : error.message;
    }
}
function changeSelection(next, manual=false) {
    if (pending) return;
    ++version;
    cancelDetection?.();
    selectBoxes(next,manual);
}
document.querySelector('#auto-items').onclick = () => changeSelection(automatic);
document.querySelector('#whole-image').onclick = () => changeSelection([[0,0,canvas.width,canvas.height]]);
document.querySelector('#split-items').onclick = () => {
    changeSelection(itemRegions.split(canvas.width,canvas.height,splitVertical));
    splitVertical = !splitVertical;
    help.textContent = 'Two areas selected. Click Split in two again to switch direction.';
};
document.querySelector('#draw-items').onclick = () => changeSelection([],true);
document.querySelector('#undo-item').onclick = () => changeSelection(boxes.slice(0,-1),true);
function point(e) {
    const r = canvas.getBoundingClientRect();
    const clamp = v => Math.max(0,Math.min(1,v));
    return [canvas.width*clamp((e.clientX-r.left)/r.width),canvas.height*clamp((e.clientY-r.top)/r.height)];
}
function rectangle(e) {
    const [x,y] = point(e), [a,b] = startPoint;
    return [Math.min(x,a),Math.min(y,b),Math.abs(x-a),Math.abs(y-b)];
}
canvas.onpointerdown = e => {
    if (!drawing || boxes.length>=4 || pending || !e.isPrimary) return;
    startPoint = point(e); canvas.setPointerCapture(e.pointerId);
};
canvas.onpointermove = e => { if (startPoint && e.isPrimary) paint(rectangle(e)); };
canvas.onpointerup = e => {
    if (!startPoint || !e.isPrimary) return;
    const box = rectangle(e);
    startPoint = null;
    if (Math.min(box[2],box[3]) >= 8) changeSelection([...boxes,box],true);
    else paint();
};
canvas.onpointercancel = () => { startPoint = null; paint(); };

async function encodeCrop([x,y,w,h],index) {
    const tile = document.createElement('canvas');
    tile.width = tile.height = 320;
    const context = tile.getContext('2d');
    context.fillStyle = '#fff'; context.fillRect(0,0,320,320);
    const scale = 320/Math.max(w,h);
    context.drawImage(source,x,y,w,h,(320-w*scale)/2,(320-h*scale)/2,w*scale,h*scale);
    const blob = await new Promise(resolve => tile.toBlob(resolve,'image/jpeg',.93));
    if (!blob) throw Error('Image compression failed.');
    return new File([blob],'item-'+(index+1)+'.jpg',{type:'image/jpeg'});
}
fileInput.addEventListener('change', showPreview);
for (const type of ['dragenter', 'dragover', 'dragleave', 'drop']) {
    zone.addEventListener(type, event => {
        event.preventDefault();
        zone.classList.toggle('dragging', type === 'dragover' || type === 'dragenter');
        if (type === 'drop' && event.dataTransfer.files.length) {
            const transfer = new DataTransfer();
            transfer.items.add(event.dataTransfer.files[0]);
            fileInput.files = transfer.files;
            showPreview();
        }
    });
}
const visualForm = visual.querySelector('form');
visualForm.addEventListener('submit', async event => {
    event.preventDefault();
    if (pending || !boxes.length || submit.disabled) return;
    ++version;
    pending = true;
    busy.hidden = false; submit.disabled = true;
    try {
        const crops = await Promise.all(boxes.map(encodeCrop));
        const transfer = new DataTransfer();
        crops.forEach(file => transfer.items.add(file));
        fileInput.multiple = true;
        fileInput.files = transfer.files;
        if (fileInput.files.length !== crops.length) throw Error('Could not prepare image regions.');
        HTMLFormElement.prototype.submit.call(visualForm);
    } catch (error) {
        pending = false; busy.hidden = true; submit.disabled = false;
        message.textContent = error.message;
    }
});
window.addEventListener('pageshow', () => {
    busy.hidden = true; pending = false; submit.disabled = !boxes.length;
});
document.addEventListener('click', event => {
    if (event.target.closest('[data-visual]')) visual.showModal();
    if (event.target.closest('[data-close]')) event.target.closest('dialog').close();
    const menu = document.querySelector('.user-menu');
    if (menu && !menu.contains(event.target)) menu.open = false;
    const button = event.target.closest('.quick');
    if (!button) return;
    const card = button.closest('.product-card');
    const dialog = document.querySelector('#quick-dialog');
    const photo = card.querySelector('.product-photo img');
    const img = dialog.querySelector('img');
    img.hidden = !photo;
    if (photo) img.src = photo.src;
    const link = card.querySelector('h3 a');
    dialog.querySelector('h2').textContent = link.textContent;
    dialog.querySelector('a').href = link.href;
    dialog.querySelector('.price').textContent = card.querySelector('.price').textContent;
    dialog.querySelector('small').textContent = card.querySelector('small').textContent;
    dialog.showModal();
});
document.addEventListener('change', event => {
    if (!event.target.matches('.variants input')) return;
    const quantity = event.target.form.elements.Quantity;
    quantity.max = event.target.dataset.stock;
    if (Number(quantity.value) > Number(quantity.max)) quantity.value = quantity.max;
    document.querySelector('.detail-price').textContent = event.target.dataset.price;
});
