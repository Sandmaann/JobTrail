import type {
  ApplicationResponse,
  HistoryEntryResponse,
} from '../applications/applications.service';
import type { CompanyResponse } from '../companies/companies.service';

/** Invented sample data for component tests. */
export const companyId = '22222222-2222-2222-2222-222222222222';
export const applicationId = '33333333-3333-3333-3333-333333333333';
export const postingId = '44444444-4444-4444-4444-444444444444';

export function sampleEntry(overrides: Partial<HistoryEntryResponse> = {}): HistoryEntryResponse {
  return {
    id: crypto.randomUUID(),
    occurredOn: '2026-11-20',
    type: 'Mail',
    direction: 'Incoming',
    contactId: null,
    participant: null,
    content: null,
    feedback: null,
    nextStep: null,
    nextStepDue: null,
    inReplyToId: null,
    ...overrides,
  };
}

export function sampleApplication(
  overrides: Partial<ApplicationResponse> = {},
): ApplicationResponse {
  return {
    id: applicationId,
    company: { id: companyId, name: 'Example Software GmbH', kind: 'Employer' },
    posting: {
      id: postingId,
      companyId,
      title: 'Software Developer',
      location: 'Example City',
      remote: 'hybrid',
      salary: '60–70k',
      description: 'Build useful things.',
      createdAt: '2026-11-01T10:00:00+00:00',
      archivedAt: null,
      status: 'Interesting',
      score: null,
      filter: null,
      data: { state: 'NotRequired', note: null, researchedAt: null },
      salaryEstimate: null,
      sightings: [
        {
          id: crypto.randomUUID(),
          source: 'Job portal',
          url: 'https://jobs.example.com/1',
          seenAt: '2026-11-01T10:00:00+00:00',
        },
      ],
    },
    status: 'Applied',
    nextStatuses: ['Interview', 'Offer', 'Rejected', 'Withdrawn'],
    source: 'Job portal',
    recruiterContactId: null,
    contactPersonId: null,
    postedSalary: null,
    salaryExpectation: 65000,
    appliedOn: '2026-11-02',
    interest: 4,
    nextStep: 'Wait for feedback',
    nextStepDue: '2026-12-15',
    lastContactOn: null,
    documentsSent: 'CV, cover letter',
    notes: null,
    createdAt: '2026-11-02T10:00:00+00:00',
    archivedAt: null,
    history: [],
    ...overrides,
  };
}

export function sampleCompany(overrides: Partial<CompanyResponse> = {}): CompanyResponse {
  return {
    id: companyId,
    name: 'Example Software GmbH',
    kind: 'Employer',
    location: null,
    website: null,
    notes: null,
    rating: null,
    archivedAt: null,
    contacts: [],
    ...overrides,
  };
}
