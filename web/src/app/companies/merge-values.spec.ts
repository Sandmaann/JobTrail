import { sampleCompany } from '../testing/sample-data';
import { defaultChoices, mergedInput } from './merge-values';

describe('merge values', () => {
  const target = sampleCompany({
    name: 'Muster GmbH',
    location: 'Example City',
    website: null,
    notes: 'Met at a fair.',
    rating: 4,
  });
  const other = sampleCompany({
    id: 'other',
    name: 'Muster Group',
    kind: 'Agency',
    location: 'Sample Town',
    website: 'https://muster.example.com',
    notes: 'Recruiter called.',
    rating: null,
  });

  it('keeps this company unless its value is empty', () => {
    expect(defaultChoices(target, other)).toEqual({
      name: 'this',
      kind: 'this',
      location: 'this',
      website: 'other',
      rating: 'this',
      notes: 'this',
    });
  });

  it('builds the merged values from the choices and joins both values', () => {
    const input = mergedInput(target, other, {
      name: 'other',
      kind: 'this',
      location: 'both',
      website: 'other',
      rating: 'this',
      notes: 'both',
    });

    expect(input).toEqual({
      name: 'Muster Group',
      kind: target.kind,
      location: 'Example City; Sample Town',
      website: 'https://muster.example.com',
      rating: 4,
      notes: 'Met at a fair.\n\nRecruiter called.',
    });
  });

  it('does not repeat equal values when joining', () => {
    const same = sampleCompany({ id: 'same', location: target.location });

    expect(
      mergedInput(target, same, { ...defaultChoices(target, same), location: 'both' }).location,
    ).toBe('Example City');
  });
});
