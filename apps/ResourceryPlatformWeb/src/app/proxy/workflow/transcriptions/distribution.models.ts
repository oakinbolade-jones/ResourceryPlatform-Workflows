export interface TranscriptionDistributionDto {
  id: string;
  email: string;
  firstName: string;
  surname: string;
  phoneNumber: string;
  receivesCompletionNotification: boolean;
}

export interface CreateUpdateTranscriptionDistributionDto {
  email: string;
  firstName: string;
  surname: string;
  phoneNumber: string;
  receivesCompletionNotification: boolean;
}

export interface ShareTranscriptionDto {
  transcriptionId: string;
  distributionIds: string[];
  recipientEmails: string[];
}

export interface PreviewShareTranscriptionDto {
  transcriptionId: string;
}

export interface RoundOffTranscriptionDto {
  transcriptionId: string;
  distributionIds: string[];
  recipientEmails: string[];
}
