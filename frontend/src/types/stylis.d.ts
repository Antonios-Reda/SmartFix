// stylis ships without bundled types; only `prefixer` is used (passed straight to Emotion's createCache).
declare module 'stylis' {
  import type { StylisPlugin } from '@emotion/cache';
  export const prefixer: StylisPlugin;
}
