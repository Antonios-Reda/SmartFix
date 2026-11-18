import { useEffect, useState } from 'react';
import { fetchProtectedBlobUrl } from '@/api/client';

/** Loads an authenticated file (cookies are not sent by <img> across origins in all setups) and exposes an object URL. */
export function useProtectedImage(url: string | null | undefined): { src: string | null; loading: boolean; error: boolean } {
  const [src, setSrc] = useState<string | null>(null);
  const [loading, setLoading] = useState(Boolean(url));
  const [error, setError] = useState(false);

  useEffect(() => {
    let objectUrl: string | null = null;
    let cancelled = false;
    setSrc(null);
    setError(false);
    if (!url) {
      setLoading(false);
      return;
    }
    setLoading(true);
    fetchProtectedBlobUrl(url)
      .then((u) => {
        if (cancelled) {
          URL.revokeObjectURL(u);
          return;
        }
        objectUrl = u;
        setSrc(u);
      })
      .catch(() => !cancelled && setError(true))
      .finally(() => !cancelled && setLoading(false));
    return () => {
      cancelled = true;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [url]);

  return { src, loading, error };
}
