import { texts } from '../texts.ts';
import { errorText, toCaptureRequest, type CapturePreview } from './capture.ts';

const preview: CapturePreview = {
  draft: {
    company: 'Example Software GmbH',
    title: 'Software Developer',
    location: null,
    remote: null,
    salary: null,
    description: null,
    contact: null,
    source: null,
    url: 'https://jobs.example.com/1',
  },
  aiUsed: true,
  aiLogId: null,
  inputTruncated: false,
  existingCompany: { id: 'company-1', name: 'Example Software GmbH' },
  existingPosting: { id: 'posting-1', title: 'Software Developer', applicationIds: [] },
};

const fields = {
  company: 'Example Software GmbH',
  title: ' Software Developer ',
  location: ' ',
  remote: '',
  salary: '',
};

describe('toCaptureRequest', () => {
  it('uses the known company and posting while the company name is unchanged', () => {
    const request = toCaptureRequest(preview, fields, true, false);

    expect(request).toMatchObject({
      companyId: 'company-1',
      existingPostingId: 'posting-1',
      title: 'Software Developer',
      location: null,
    });
  });

  it('drops the known records when the company was renamed or the user opted out', () => {
    expect(
      toCaptureRequest(preview, { ...fields, company: 'Other GmbH' }, true, false),
    ).toMatchObject({ companyId: null, existingPostingId: null });
    expect(toCaptureRequest(preview, fields, false, false)).toMatchObject({
      companyId: 'company-1',
      existingPostingId: null,
    });
  });
});

describe('errorText', () => {
  it('prefers the problem code, then the status', () => {
    expect(errorText(429, { code: 'ai_rate_limited' })).toBe(texts.popup.errors.aiRateLimited);
    expect(errorText(403, null)).toBe(texts.popup.errors.forbidden);
    expect(errorText(400, { code: 'validation' })).toBe(texts.popup.errors.invalid);
    expect(errorText(500, null)).toBe(texts.popup.errors.unknown);
    expect(errorText(null, new TypeError('x'))).toBe(texts.popup.errors.unreachable);
  });
});
