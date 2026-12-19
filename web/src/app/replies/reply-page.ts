import { Clipboard } from '@angular/cdk/clipboard';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnInit,
  signal,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  ApplicationsService,
  type ApplicationResponse,
} from '../applications/applications.service';
import { CaptureService } from '../capture/capture.service';
import { CompaniesService, type ContactResponse } from '../companies/companies.service';
import { de } from '../i18n/de';
import { PageHeader } from '../shared/page-header';
import { confirm } from '../shared/confirm-dialog';
import { problemMessage } from '../shared/problems';
import { ReplyCompleteDialog, type ReplyCompleteDialogData } from './reply-complete-dialog';
import { ReplyService, replyTextLimits, type ReplyDraft } from './reply.service';

/**
 * Reply to an incoming message of an application: paste the message, let the AI draft a reply, edit it, copy it or
 * open it as mail. Copying or opening the mail opens the completion dialog, which records the message and the reply
 * in the history. Nothing is stored before that.
 */
@Component({
  selector: 'app-reply-page',
  imports: [MatButtonModule, MatFormFieldModule, MatInputModule, PageHeader, ReactiveFormsModule],
  templateUrl: './reply-page.html',
  styleUrls: ['../applications/detail-sections.scss', './reply-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'beforeUnload($event)' },
})
export class ReplyPage implements OnInit {
  private readonly service = inject(ReplyService);
  private readonly applications = inject(ApplicationsService);
  private readonly companies = inject(CompaniesService);
  private readonly capture = inject(CaptureService);
  private readonly clipboard = inject(Clipboard);
  private readonly dialog = inject(MatDialog);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly t = de;
  protected readonly application = signal<ApplicationResponse | null>(null);
  protected readonly contacts = signal<ContactResponse[]>([]);
  protected readonly aiAvailable = signal<boolean | null>(null);
  protected readonly draft = signal<ReplyDraft | null>(null);
  protected readonly drafting = signal(false);
  protected readonly copied = signal(false);
  protected readonly error = signal<string | null>(null);
  private completed = false;

  protected readonly message = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(replyTextLimits.message)],
  });
  protected readonly instructions = new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(replyTextLimits.instructions)],
  });
  protected readonly subject = new FormControl('', { nonNullable: true });
  protected readonly body = new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(replyTextLimits.body)],
  });

  private readonly subjectValue = toSignal(this.subject.valueChanges, { initialValue: '' });
  private readonly bodyValue = toSignal(this.body.valueChanges, { initialValue: '' });

  protected readonly canDraft = computed(() => this.aiAvailable() === true && !this.drafting());

  /** Recipient: the suggested contact's email, if known. */
  private readonly recipient = computed(() => {
    const contactId = this.draft()?.suggestions.contactId;
    return this.contacts().find((c) => c.id === contactId)?.email ?? '';
  });

  protected readonly mailtoUrl = computed(() => {
    const params = [
      `subject=${encodeURIComponent(this.subjectValue())}`,
      `body=${encodeURIComponent(this.bodyValue())}`,
    ];
    return `mailto:${encodeURIComponent(this.recipient()).replace('%40', '@')}?${params.join('&')}`;
  });

  private get id(): string {
    return this.route.snapshot.paramMap.get('id') ?? '';
  }

  async ngOnInit(): Promise<void> {
    const [application, status] = await Promise.all([
      this.applications.get(this.id),
      this.capture.aiStatus(),
    ]);
    this.aiAvailable.set(status.ok ? status.data.available : false);
    if (!application.ok) {
      this.error.set(problemMessage(application.error));
      return;
    }
    this.application.set(application.data);
    const company = await this.companies.get(application.data.company.id);
    if (company.ok) {
      this.contacts.set(company.data.contacts.filter((c) => !c.archivedAt));
    }
    this.body.valueChanges.subscribe(() => this.copied.set(false));
  }

  protected async createDraft(): Promise<void> {
    if (!this.canDraft()) {
      return;
    }
    if (this.message.invalid || this.instructions.invalid) {
      this.message.markAsTouched();
      return;
    }
    if (this.draft() && this.body.value.trim()) {
      const confirmed = await confirm(this.dialog, {
        title: this.t.reply.replaceTitle,
        message: this.t.reply.replaceMessage,
        confirm: this.t.reply.replaceConfirm,
      });
      if (!confirmed) {
        return;
      }
    }
    this.drafting.set(true);
    this.error.set(null);
    const result = await this.service.draft(
      this.id,
      this.message.value.trim(),
      this.instructions.value.trim() || null,
    );
    this.drafting.set(false);
    if (result.ok) {
      this.draft.set(result.data);
      this.subject.setValue(result.data.subject ?? '');
      this.body.setValue(result.data.body);
    } else {
      this.error.set(problemMessage(result.error));
    }
  }

  protected async copy(): Promise<void> {
    this.copied.set(this.clipboard.copy(this.body.value));
    if (this.copied()) {
      await this.openCompletion();
    }
  }

  /** The link opens the mail program itself; afterwards the reply is to be recorded. */
  protected async mailOpened(): Promise<void> {
    await this.openCompletion();
  }

  protected async openCompletion(): Promise<void> {
    const application = this.application();
    if (!application) {
      return;
    }
    const subject = this.subject.value.trim();
    const body = this.body.value.trim();
    const data: ReplyCompleteDialogData = {
      application,
      contacts: this.contacts(),
      message: this.message.value.trim(),
      reply: subject && body ? `${this.t.reply.subjectPrefix} ${subject}\n\n${body}` : body,
      suggestions: this.draft()?.suggestions ?? null,
    };
    const ref = this.dialog.open<ReplyCompleteDialog, ReplyCompleteDialogData, ApplicationResponse>(
      ReplyCompleteDialog,
      { data, width: '600px', maxWidth: '95vw' },
    );
    const changed = await firstValueFrom(ref.afterClosed());
    if (changed) {
      this.completed = true;
      await this.router.navigate(['/applications', application.id], { replaceUrl: true });
    }
  }

  /** True while a message or reply was entered and not recorded yet. */
  hasUnsavedText(): boolean {
    return !this.completed && (!!this.message.value.trim() || !!this.body.value.trim());
  }

  /** Used by the route's leave guard: asks before a message or draft that was not recorded is lost. */
  async canLeave(): Promise<boolean> {
    if (!this.hasUnsavedText()) {
      return true;
    }
    return confirm(this.dialog, {
      title: this.t.reply.leaveTitle,
      message: this.t.reply.leaveMessage,
      confirm: this.t.reply.leaveConfirm,
    });
  }

  protected beforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedText()) {
      event.preventDefault();
    }
  }
}
