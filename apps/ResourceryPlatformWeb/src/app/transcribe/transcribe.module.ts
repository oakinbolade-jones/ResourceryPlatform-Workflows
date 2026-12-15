import { NgModule } from '@angular/core';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { NgbTooltipModule } from '@ng-bootstrap/ng-bootstrap';
import { SharedModule } from '../shared/shared.module';
import { TranscribeRoutingModule } from './transcribe-routing.module';
import { TranscribeComponent } from './transcribe.component';
import { ListTranscriptionComponent } from './list-transcription/list-transcription.component';
import { ViewTranscriptionComponent } from './view-transcription/view-transcription.component';
import { EditTranscriptionsComponent } from './edit-transcriptions/edit-transcriptions.component';
import { TranscribeStatusComponent } from './transcribe-status/transcribe-status.component';
import { TranscriptionDistributionComponent } from './transcription-distribution/transcription-distribution.component';
import { TranscriptionRoundUpComponent } from './transcription-roundup/transcription-roundup.component';
import { TranscriptionReportingComponent } from './transcription-reporting/transcription-reporting.component';

@NgModule({
  declarations: [
    TranscribeComponent,
    ViewTranscriptionComponent,
    ListTranscriptionComponent,
    EditTranscriptionsComponent,
    TranscribeStatusComponent,
    TranscriptionDistributionComponent,
    TranscriptionRoundUpComponent,
    TranscriptionReportingComponent,
  ],
  imports: [SharedModule, TranscribeRoutingModule, ReactiveFormsModule, FormsModule, NgbTooltipModule],
})
export class TranscribeModule {}
