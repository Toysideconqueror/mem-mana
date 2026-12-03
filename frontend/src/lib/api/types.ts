import type { components } from "./generated/schema";

/** Every DTO of the API, generated from Swagger (`pnpm gen:api`). Never edit generated/schema.ts by hand. */
export type Schemas = components["schemas"];

export type Me = Schemas["MeResponse"];
export type StaffRole = Schemas["StaffRole"];
export type RoundDecision = Schemas["RoundDecision"];
export type ApplicantStatus = Schemas["ApplicantStatus"];
export type CampaignStatus = Schemas["CampaignStatus"];
export type PublicCampaign = Schemas["PublicCampaignResponse"];
export type Campaign = Schemas["CampaignResponse"];
export type ApplicationSummary = Schemas["ApplicationSummaryResponse"];
export type ApplicationDetail = Schemas["ApplicationDetailResponse"];
export type MyApplication = Schemas["MyApplicationResponse"];
export type MySlots = Schemas["MySlotsResponse"];
export type Slot = Schemas["SlotResponse"];
export type StaffPermission = Schemas["StaffPermissionResponse"];
export type Criterion = Schemas["CriterionResponse"];
export type Evaluation = Schemas["EvaluationResponse"];
export type EmailDelivery = Schemas["EmailDeliveryResponse"];
