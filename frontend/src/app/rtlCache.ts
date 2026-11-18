import createCache, { type EmotionCache } from '@emotion/cache';
import { prefixer } from 'stylis';
import rtlPlugin from 'stylis-plugin-rtl';

// Two Emotion caches: the RTL one flips logical CSS through stylis-plugin-rtl.
export const rtlCache: EmotionCache = createCache({ key: 'mui-rtl', stylisPlugins: [prefixer, rtlPlugin] });
export const ltrCache: EmotionCache = createCache({ key: 'mui' });
