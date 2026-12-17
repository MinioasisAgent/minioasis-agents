import type { components } from "@/api/generated/schema";

/**
 * The API's types for the upgrade and the renewal of a membership (brief
 * 029, FE-005).
 */

export type UpgradeOption = components["schemas"]["UpgradeOption"];
export type UpgradeOptions = components["schemas"]["UpgradeOptions"];
export type RenewalOption = components["schemas"]["RenewalOption"];
export type RenewalOptions = components["schemas"]["RenewalOptions"];
export type MembershipChange = components["schemas"]["MembershipChange"];
export type UpgradeResult = components["schemas"]["UpgradeResult"];
export type RenewalResult = components["schemas"]["RenewalResult"];
export type Termination = components["schemas"]["Termination"];
export type TerminationResult = components["schemas"]["TerminationResult"];
