import { Box } from '@mui/material';
import { useEffect } from 'react';
import { MapContainer, Marker, Polyline, Popup, TileLayer, useMap } from 'react-leaflet';
import { useTranslation } from 'react-i18next';
import L from 'leaflet';
import { DEFAULT_CENTER, TILE_ATTRIBUTION, TILE_URL, destinationIcon, technicianIcon } from './leafletSetup';

interface TrackingMapProps {
  destination: { lat: number; lng: number } | null;
  technician: { lat: number; lng: number } | null;
  height?: number;
}

function FitBounds({ points }: { points: [number, number][] }) {
  const map = useMap();
  const key = points.map((p) => p.join(',')).join('|');
  useEffect(() => {
    if (points.length === 0) return;
    if (points.length === 1) {
      map.setView(points[0], 15);
      return;
    }
    map.fitBounds(L.latLngBounds(points), { padding: [40, 40], maxZoom: 16 });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [map, key]);
  return null;
}

/** Live map: customer destination pin + technician's latest reported position with a straight-line connector. */
export function TrackingMap({ destination, technician, height = 320 }: TrackingMapProps) {
  const { t } = useTranslation();
  const points: [number, number][] = [];
  if (destination) points.push([destination.lat, destination.lng]);
  if (technician) points.push([technician.lat, technician.lng]);
  return (
    <Box sx={{ height, borderRadius: 2, overflow: 'hidden', border: 1, borderColor: 'divider' }}>
      <MapContainer center={points[0] ?? DEFAULT_CENTER} zoom={13} style={{ height: '100%', width: '100%' }}>
        <TileLayer url={TILE_URL} attribution={TILE_ATTRIBUTION} />
        <FitBounds points={points} />
        {destination && (
          <Marker position={[destination.lat, destination.lng]} icon={destinationIcon}>
            <Popup>{t('tracking.destination')}</Popup>
          </Marker>
        )}
        {technician && (
          <Marker position={[technician.lat, technician.lng]} icon={technicianIcon}>
            <Popup>{t('tracking.technicianPosition')}</Popup>
          </Marker>
        )}
        {destination && technician && <Polyline positions={points} pathOptions={{ color: '#0F4C5C', dashArray: '6 8', weight: 3 }} />}
      </MapContainer>
    </Box>
  );
}
