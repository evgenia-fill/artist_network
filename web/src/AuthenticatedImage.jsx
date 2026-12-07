import { useEffect, useState } from 'react';
import { authenticatedFetch } from './api.js';

export default function AuthenticatedImage({ src, alt = '', ...props }) {
    const [image, setImage] = useState(null);

    useEffect(() => {
        if (!src || src.startsWith('data:')) return;

        let objectUrl;

        const controller = new AbortController();

        async function loadImage() {
            try {
                const response = await authenticatedFetch(src, { signal: controller.signal });
                const blob = await response.blob();
                if (controller.signal.aborted) return;
                objectUrl = URL.createObjectURL(blob);
                setImage({ src, url: objectUrl });
            } catch (error) {
                if (error.name !== 'AbortError') {
                    setImage({ src, error: error.message });
                }
            }
        }

        loadImage();

        return () => {
            controller.abort();
            if (objectUrl) URL.revokeObjectURL(objectUrl);
        };
    }, [src]);

    if (image?.error && image.src === src) {
        return <span className="error" role="status">{image.error}</span>;
    }

    const imageUrl = src?.startsWith('data:') ? src : image?.src === src ? image.url : null;
    if (!imageUrl) return null;
    return <img src={imageUrl} alt={alt} {...props} />;
}
