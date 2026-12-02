export type UserRole = "Admin" | "ClubManager" | "Interviewer" | "Applicant";

export type CampaignStatus = "Draft" | "Open" | "Closed";

export type ApplicationStatus =
  | "Submitted"
  | "ApprovedForRound1"
  | "Round1Booked"
  | "Round1Passed"
  | "Round1Failed"
  | "Round2Booked"
  | "Accepted"
  | "Rejected";

export type BookingStatus = "Active" | "Cancelled";

export type EvaluationRecommendation = "Pass" | "Fail" | "Consider";

export interface UserSummaryDto {
  id: string;
  email: string;
  fullName: string;
  studentCode?: string | null;
  phone?: string | null;
  role: UserRole;
  clubId?: string | null;
  clubName?: string | null;
}

export interface AuthResponse {
  accessToken: string;
  user: UserSummaryDto;
}

export interface RegisterRequest {
  email: string;
  password: string;
  fullName: string;
  studentCode?: string | null;
  phone?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface ClubDto {
  id: string;
  name: string;
  slug: string;
  description: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreateClubRequest {
  name: string;
  slug?: string | null;
  description: string;
}

export interface UpdateClubRequest {
  name: string;
  slug?: string | null;
  description: string;
  isActive: boolean;
}

export interface UserAdminDto {
  id: string;
  email: string;
  fullName: string;
  studentCode?: string | null;
  phone?: string | null;
  role: UserRole;
  clubId?: string | null;
  clubName?: string | null;
  createdAtUtc: string;
}

export interface AssignUserRoleRequest {
  role: UserRole;
  clubId?: string | null;
}

export interface CampaignDto {
  id: string;
  clubId: string;
  clubName: string;
  title: string;
  description: string;
  status: CampaignStatus;
  applicationDeadlineUtc: string;
  round1Title: string;
  round2Title: string;
  applicationCount: number;
  createdAtUtc: string;
}

export interface CreateCampaignRequest {
  clubId?: string | null;
  title: string;
  description: string;
  applicationDeadlineUtc: string;
  round1Title: string;
  round2Title: string;
}

export interface UpdateCampaignRequest {
  title: string;
  description: string;
  applicationDeadlineUtc: string;
  round1Title: string;
  round2Title: string;
}

export interface ApplicationDto {
  id: string;
  campaignId: string;
  campaignTitle: string;
  clubId: string;
  clubName: string;
  applicantId: string;
  applicantName: string;
  applicantEmail: string;
  studentCode?: string | null;
  motivation: string;
  portfolioUrl?: string | null;
  status: ApplicationStatus;
  createdAtUtc: string;
}

export interface CreateApplicationRequest {
  campaignId: string;
  motivation: string;
  portfolioUrl?: string | null;
}

export interface InterviewerBriefDto {
  id: string;
  fullName: string;
  email: string;
}

export interface InterviewSlotDto {
  id: string;
  campaignId: string;
  roundNumber: 1 | 2;
  startTimeUtc: string;
  endTimeUtc: string;
  location: string;
  capacity: number;
  bookedCount: number;
  availableSeats: number;
  interviewers: InterviewerBriefDto[];
}

export interface CreateInterviewSlotRequest {
  roundNumber: 1 | 2;
  startTimeUtc: string;
  endTimeUtc: string;
  location: string;
  capacity: number;
}

export interface AssignmentDto {
  id: string;
  interviewSlotId: string;
  interviewerId: string;
  interviewerName: string;
  interviewerEmail: string;
}

export interface SlotApplicantDto {
  applicationId: string;
  applicantId: string;
  applicantName: string;
  applicantEmail: string;
  studentCode?: string | null;
  motivation: string;
  portfolioUrl?: string | null;
  status: ApplicationStatus;
  hasMyEvaluation: boolean;
}

export interface AssignedSlotDto {
  slotId: string;
  campaignId: string;
  campaignTitle: string;
  roundNumber: 1 | 2;
  startTimeUtc: string;
  endTimeUtc: string;
  location: string;
  capacity: number;
  bookedCount: number;
  applicants: SlotApplicantDto[];
}

export interface BookingDto {
  id: string;
  applicationId: string;
  campaignId: string;
  campaignTitle: string;
  interviewSlotId: string;
  roundNumber: 1 | 2;
  startTimeUtc: string;
  endTimeUtc: string;
  location: string;
  status: BookingStatus;
  createdAtUtc: string;
}

export interface SubmitEvaluationRequest {
  applicationId: string;
  interviewSlotId: string;
  communicationScore: number;
  technicalScore: number;
  cultureFitScore: number;
  recommendation: EvaluationRecommendation;
  internalNotes: string;
}

export interface EvaluationPrivateDto {
  id: string;
  applicationId: string;
  interviewSlotId: string;
  interviewerId: string;
  interviewerName: string;
  roundNumber: 1 | 2;
  communicationScore: number;
  technicalScore: number;
  cultureFitScore: number;
  totalScore: number;
  recommendation: EvaluationRecommendation;
  internalNotes: string;
  updatedAtUtc: string;
}

export interface EvaluationSummaryRowDto {
  applicationId: string;
  applicantName: string;
  applicantEmail: string;
  applicationStatus: ApplicationStatus;
  roundNumber: 1 | 2;
  evaluationCount: number;
  averageTotalScore?: number | null;
  evaluations: EvaluationPrivateDto[];
}

export interface ApplicantResultDto {
  applicationId: string;
  campaignId: string;
  campaignTitle: string;
  status: ApplicationStatus;
  round1Outcome: string;
  round2Outcome: string;
  finalDecision: string;
}

export interface CampaignFunnelDto {
  campaignId: string;
  campaignTitle: string;
  totalSubmitted: number;
  approvedForRound1: number;
  round1Booked: number;
  round1Passed: number;
  round1Failed: number;
  round2Booked: number;
  accepted: number;
  rejected: number;
}
