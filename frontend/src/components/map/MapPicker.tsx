import { Box, Button, Stack, Typography } from '@mui/material';
import MyLocationIcon from '@mui/icons-material/MyLocation';
import { useEffect, useState } from 'react';
import { MapContainer, Marker, TileLayer, useMap, useMapEvents } from 'react-leaflet';
import { useTranslation } from 'react-i18next';
import { DEFAULT_CENTER, TILE_ATTRIBUTION, TILE_URL, destinationIcon } from './leafletSetup';

interface MapPickerProps {
  value: { lat: number; lng: number } | null;
  onChange: (value: { lat: number; lng: number } | null) => void;
  height?: number;
}

function ClickHandler({ onPick }: { onPick: (lat: number, lng: number) => void }) {
  useMapEvents({ click: (e) => onPick(e.latlng.lat, e.latlng.lng) });
  return null;
}

function Recenter({ position }: { position: [number, number] | null }) {
  const map = useMap();
  useEffect(() => {
    if (position) map.setView(position, Math.max(map.getZoom(), 15));
  }, [map, position]);
  return null;
}

/** Lets the customer drop a pin for the service address. Uses the browser Geolocation API with explicit consent. */
export function MapPicker({ value, onChange, height = 280 }: MapPickerProps) {
  const { t } = useTranslation();
  const [geoError, setGeoError] = useState<string | null>(null);
  const position: [number, number] | null = value ? [value.lat, value.lng] : null;

  const locate = () => {
    if (!('geolocation' in navigator)) {
      setGeoError(t('map.geolocationUnsupported'));
      return;
    }
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        setGeoError(null);
        onChange({ lat: Number(pos.coords.latitude.toFixed(6)), lng: Number(pos.coords.longitude.toFixed(6)) });
      },
      () => setGeoError(t('map.geolocationDenied')),
      { enableHighAccuracy: true, timeout: 10000 },
    );
  };

  return (
    <Box>
      <Stack direction="row" justifyContent="space-between" alignItems="center" sx={{ mb: 1 }} flexWrap="wrap" useFlexGap>
        <Typography variant="body2" color="text.secondary">
          {position ? t('map.pinned', { lat: position[0].toFixed(5), lng: position[1].toFixed(5) }) : t('map.clickToPin')}
        </Typography>
        <Stack direction="row" spacing={1}>
          <Button size="small" startIcon={<MyLocationIcon />} onClick={locate}>
            {t('map.useMyLocation')}
          </Button>
          {position && (
            <Button size="small" color="inherit" onClick={() => onChange(null)}>
              {t('common.clear')}
            </Button>
          )}
        </Stack>
      </Stack>
      <Box sx={{ height, borderRadius: 2, overflow: 'hidden', border: 1, borderColor: 'divider' }}>
        <MapContainer center={position ?? DEFAULT_CENTER} zoom={position ? 15 : 11} style={{ height: '100%', width: '100%' }} scrollWheelZoom>
          <TileLayer url={TILE_URL} attribution={TILE_ATTRIBUTION} />
          <ClickHandler onPick={(lat, lng) => onChange({ lat: Number(lat.toFixed(6)), lng: Number(lng.toFixed(6)) })} />
          <Recenter position={position} />
          {position && <Marker position={position} icon={destinationIcon} />}
        </MapContainer>
      </Box>
      {geoError && (
        <Typography variant="caption" color="error">
          {geoError}
        </Typography>
      )}
    </Box>
  );
}
