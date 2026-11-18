import L from 'leaflet';
import 'leaflet/dist/leaflet.css';

// Vite does not resolve Leaflet's default marker URLs; build the icons explicitly with inline SVG data URIs.
const pin = (color: string) =>
  `data:image/svg+xml;charset=utf-8,${encodeURIComponent(
    `<svg xmlns="http://www.w3.org/2000/svg" width="30" height="42" viewBox="0 0 30 42"><path d="M15 1C7.3 1 1 7.3 1 15c0 10.5 14 26 14 26s14-15.5 14-26C29 7.3 22.7 1 15 1z" fill="${color}" stroke="#fff" stroke-width="2"/><circle cx="15" cy="15" r="5.5" fill="#fff"/></svg>`,
  )}`;

export const destinationIcon = L.icon({ iconUrl: pin('#0F4C5C'), iconSize: [30, 42], iconAnchor: [15, 41], popupAnchor: [0, -36] });
export const technicianIcon = L.icon({ iconUrl: pin('#E0A526'), iconSize: [30, 42], iconAnchor: [15, 41], popupAnchor: [0, -36] });

export const TILE_URL = import.meta.env.VITE_MAP_TILE_URL ?? 'https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png';
export const TILE_ATTRIBUTION = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors';
/** Cairo – sensible default centre for an Egyptian marketplace. */
export const DEFAULT_CENTER: [number, number] = [30.0444, 31.2357];
