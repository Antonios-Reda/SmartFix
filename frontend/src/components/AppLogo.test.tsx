import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderWithProviders } from '@/test/utils';
import { AppLogo, LogoMark } from './AppLogo';

describe('AppLogo', () => {
  it('renders the house + wrench mark with the wordmark (teal/amber flat palette, no gradients)', () => {
    renderWithProviders(<AppLogo />);
    const logo = screen.getByTestId('app-logo');
    expect(logo).toHaveTextContent('SmartFix');
    const svg = logo.querySelector('svg')!;
    expect(svg.querySelectorAll('path')).toHaveLength(4);
    expect(svg.querySelector('rect')).toHaveAttribute('fill', '#0F4C5C');
    expect(svg.innerHTML).not.toMatch(/gradient/i);
    expect(svg.innerHTML).toContain('#E0A526');
  });

  it('supports the icon-only variant with an accessible name', () => {
    renderWithProviders(<AppLogo variant="icon" />);
    expect(screen.getByTestId('app-logo')).not.toHaveTextContent('SmartFix');
    expect(screen.getByRole('img', { name: 'SmartFix' })).toBeInTheDocument();
  });

  it('draws the outline variant without a tile', () => {
    renderWithProviders(<LogoMark tile={false} title="SmartFix" />);
    const svg = screen.getByRole('img', { name: 'SmartFix' });
    expect(svg.querySelector('rect')).toBeNull();
  });
});
