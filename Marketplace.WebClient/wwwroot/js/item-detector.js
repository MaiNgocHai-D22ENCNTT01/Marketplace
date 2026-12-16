// Keep inference off the UI thread. Only the model and libraries are fetched.
let model;
self.onmessage = async ({data: {pixels, width, height, id}}) => {
    let tensor;
    try {
        if (!model) {
            importScripts('https://cdn.jsdelivr.net/npm/@tensorflow/tfjs@4.22.0/dist/tf.min.js',
                          'https://cdn.jsdelivr.net/npm/@tensorflow-models/coco-ssd@2.2.3/dist/coco-ssd.min.js');
            await tf.setBackend('cpu');
            await tf.ready();
            model = await cocoSsd.load({base:'lite_mobilenet_v2'});
        }
        const rgb = new Int32Array(width * height * 3);
        for (let i=0, j=0; i<pixels.length; i+=4) {
            rgb[j++] = pixels[i]; rgb[j++] = pixels[i+1]; rgb[j++] = pixels[i+2];
        }
        tensor = tf.tensor3d(rgb, [height,width,3], 'int32');
        self.postMessage({id, results:await model.detect(tensor, 12, .38)});
    } catch {
        self.postMessage({id, results:[]});
    } finally {
        tensor?.dispose();
    }
};
