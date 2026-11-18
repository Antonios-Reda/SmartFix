import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { beforeEach, describe, expect, it } from 'vitest';
import i18n from '@/i18n';
import { FilePicker } from './FilePicker';

function Harness({ maxFiles = 1, maxSizeMb = 10, accept = 'image/jpeg,image/png,image/webp,application/pdf' }: { maxFiles?: number; maxSizeMb?: number; accept?: string }) {
  const [files, setFiles] = useState<File[]>([]);
  return <FilePicker label="Choose receipt" files={files} onChange={setFiles} accept={accept} maxFiles={maxFiles} maxSizeMb={maxSizeMb} multiple={maxFiles > 1} />;
}

function makeFile(name: string, type: string, sizeBytes: number): File {
  const file = new File(['x'], name, { type });
  Object.defineProperty(file, 'size', { value: sizeBytes });
  return file;
}

describe('FilePicker (payment proof upload)', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en');
  });

  it('accepts an image receipt within the size limit', () => {
    render(<Harness />);
    const input = screen.getByTestId('file-input');
    fireEvent.change(input, { target: { files: [makeFile('receipt.jpg', 'image/jpeg', 500 * 1024)] } });
    expect(screen.getByText(/receipt\.jpg/)).toBeInTheDocument();
  });

  it('rejects files above the size limit and explains why', () => {
    render(<Harness maxSizeMb={10} />);
    fireEvent.change(screen.getByTestId('file-input'), { target: { files: [makeFile('huge.pdf', 'application/pdf', 11 * 1024 * 1024)] } });
    expect(screen.queryByText(/huge\.pdf/)).not.toBeInTheDocument();
    expect(screen.getByText('The file is too large.')).toBeInTheDocument();
  });

  it('rejects disallowed file types', () => {
    render(<Harness />);
    fireEvent.change(screen.getByTestId('file-input'), { target: { files: [makeFile('script.exe', 'application/x-msdownload', 1024)] } });
    expect(screen.queryByText(/script\.exe/)).not.toBeInTheDocument();
    expect(screen.getByText('This file type is not allowed.')).toBeInTheDocument();
  });

  it('caps the number of files', () => {
    render(<Harness maxFiles={2} />);
    const files = [1, 2, 3].map((i) => makeFile(`p${i}.png`, 'image/png', 1024));
    fireEvent.change(screen.getByTestId('file-input'), { target: { files } });
    expect(screen.getByText(/p1\.png/)).toBeInTheDocument();
    expect(screen.getByText(/p2\.png/)).toBeInTheDocument();
    expect(screen.queryByText(/p3\.png/)).not.toBeInTheDocument();
    expect(screen.getByText('Too many files.')).toBeInTheDocument();
  });
});
