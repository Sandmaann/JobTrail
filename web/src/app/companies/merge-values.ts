import type { CompanyInput, CompanyKind, CompanyResponse } from './companies.service';

/** Which value a field of the merged company gets: this company's, the other's, or both joined. */
export type MergeChoice = 'this' | 'other' | 'both';

export type MergeField = 'name' | 'kind' | 'location' | 'website' | 'rating' | 'notes';

export const mergeFields: readonly MergeField[] = [
  'name',
  'kind',
  'location',
  'website',
  'rating',
  'notes',
];

/** Fields whose values can be kept side by side. */
export const joinableFields: readonly MergeField[] = ['location', 'notes'];

export type MergeChoices = Record<MergeField, MergeChoice>;

type FieldValue = string | number | null;

export function fieldValue(company: CompanyResponse, field: MergeField): FieldValue {
  return company[field] ?? null;
}

/** Keeps this company's value unless it is empty and the other has one. */
export function defaultChoices(target: CompanyResponse, other: CompanyResponse): MergeChoices {
  const choices = {} as MergeChoices;
  for (const field of mergeFields) {
    const mine = fieldValue(target, field);
    const theirs = fieldValue(other, field);
    choices[field] =
      (mine === null || mine === '') && theirs !== null && theirs !== '' ? 'other' : 'this';
  }
  return choices;
}

function join(mine: FieldValue, theirs: FieldValue, separator: string): string | null {
  const parts = [mine, theirs].filter((v): v is string => typeof v === 'string' && v.trim() !== '');
  return parts.length === 0 ? null : [...new Set(parts)].join(separator);
}

/** The values of the merged company for the chosen fields. */
export function mergedInput(
  target: CompanyResponse,
  other: CompanyResponse,
  choices: MergeChoices,
): CompanyInput {
  const pick = (field: MergeField): FieldValue => {
    const mine = fieldValue(target, field);
    const theirs = fieldValue(other, field);
    switch (choices[field]) {
      case 'other':
        return theirs;
      case 'both':
        return join(mine, theirs, field === 'notes' ? '\n\n' : '; ');
      default:
        return mine;
    }
  };
  return {
    name: (pick('name') as string | null) ?? target.name,
    kind: (pick('kind') as CompanyKind | null) ?? target.kind,
    location: pick('location') as string | null,
    website: pick('website') as string | null,
    rating: pick('rating') as number | null,
    notes: pick('notes') as string | null,
  };
}
