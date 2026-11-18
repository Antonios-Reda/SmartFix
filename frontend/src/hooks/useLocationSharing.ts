import { useCallback, useEffect, useRef, useState } from 'react';
import { bookingsApi } from '@/api/endpoints';
import { toApiError } from '@/api/errors';

const MIN_INTERVAL_MS = 5000;
const MIN_DISTANCE_M = 20;

function haversineMeters(aLat: number, aLng: number, bLat: number, bLng: number): number {
  const r = 6371000;
  const toRad = (d: number) => (d * Math.PI) / 180;
  const dLat = toRad(bLat - aLat);
  const dLng = toRad(bLng - aLng);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(toRad(aLat)) * Math.cos(toRad(bLat)) * Math.sin(dLng / 2) ** 2;
  return 2 * r * Math.asin(Math.sqrt(h));
}

export type SharingState = 'idle' | 'requesting' | 'sharing' | 'denied' | 'unsupported' | 'error';

/**
 * Real GPS sharing for technicians: navigator.geolocation.watchPosition, throttled to one update per 5 s
 * or 20 m, posted to the API (which validates status, consent and coordinates and persists LOCATION_LOGS).
 */
export function useLocationSharing(bookingId: number, enabled: boolean) {
  const [state, setState] = useState<SharingState>('idle');
  const [lastSentAt, setLastSentAt] = useState<Date | null>(null);
  const [lastError, setLastError] = useState<string | null>(null);
  const [updatesSent, setUpdatesSent] = useState(0);
  const watchRef = useRef<number | null>(null);
  const lastRef = useRef<{ lat: number; lng: number; at: number } | null>(null);
  const inFlightRef = useRef(false);

  const stop = useCallback(() => {
    if (watchRef.current !== null && 'geolocation' in navigator) navigator.geolocation.clearWatch(watchRef.current);
    watchRef.current = null;
    lastRef.current = null;
    setState('idle');
  }, []);

  useEffect(() => {
    if (!enabled) {
      stop();
      return;
    }
    if (!('geolocation' in navigator)) {
      setState('unsupported');
      return;
    }
    setState('requesting');
    watchRef.current = navigator.geolocation.watchPosition(
      (pos) => {
        setState('sharing');
        const { latitude, longitude, accuracy } = pos.coords;
        const now = Date.now();
        const last = lastRef.current;
        if (last) {
          const elapsed = now - last.at;
          const moved = haversineMeters(last.lat, last.lng, latitude, longitude);
          if (elapsed < MIN_INTERVAL_MS && moved < MIN_DISTANCE_M) return;
        }
        if (inFlightRef.current) return;
        inFlightRef.current = true;
        lastRef.current = { lat: latitude, lng: longitude, at: now };
        bookingsApi
          .sendLocation(bookingId, latitude, longitude, Number.isFinite(accuracy) ? accuracy : null)
          .then(() => {
            setLastSentAt(new Date());
            setUpdatesSent((n) => n + 1);
            setLastError(null);
          })
          .catch((error) => {
            const apiError = toApiError(error);
            setLastError(apiError.code);
            // The server refuses updates once the booking leaves ON_THE_WAY or consent is withdrawn → stop watching.
            if (apiError.code === 'TRACKING_NOT_ALLOWED' || apiError.code === 'TRACKING_CONSENT_REQUIRED') stop();
          })
          .finally(() => {
            inFlightRef.current = false;
          });
      },
      (err) => {
        setState(err.code === err.PERMISSION_DENIED ? 'denied' : 'error');
      },
      { enableHighAccuracy: true, maximumAge: 2000, timeout: 15000 },
    );
    return stop;
  }, [bookingId, enabled, stop]);

  return { state, lastSentAt, lastError, updatesSent, stop };
}
