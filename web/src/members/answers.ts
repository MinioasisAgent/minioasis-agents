import type { components } from "@/api/generated/schema";

/**
 * The API's types for members (FE-005), and the checks that an answer has the
 * shape the pages rely on. A success of another shape counts as no usable
 * answer (brief 003, part 2, step 9). These checks hold no library rule: they
 * only keep a page from showing something it cannot read.
 */

export type MemberType = components["schemas"]["MemberType"];
export type MemberGroup = components["schemas"]["MemberGroup"];
export type NewMember = components["schemas"]["NewMember"];
export type AddedMember = components["schemas"]["Member"];
export type MemberRecord = components["schemas"]["MemberRecord"];
export type EnrolmentFeePayment = AddedMember["enrolmentFeePayment"];
export type MemberSearchResult = components["schemas"]["MemberSearchResult"];
export type MemberSummary = components["schemas"]["MemberSummary"];

const payments: readonly unknown[] = [
  "none",
  "recorded",
  "not_confirmed",
] satisfies EnrolmentFeePayment[];

export function isEnrolmentFeePayment(
  value: unknown,
): value is EnrolmentFeePayment {
  return payments.includes(value);
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isFee(value: unknown): value is number {
  return typeof value === "number" && Number.isFinite(value);
}

export function isMemberTypeList(data: unknown): data is MemberType[] {
  return (
    Array.isArray(data) &&
    data.every(
      (entry) =>
        isObject(entry) &&
        typeof entry.id === "string" &&
        typeof entry.name === "string" &&
        isFee(entry.enrolmentFee),
    )
  );
}

export function isMemberGroupList(data: unknown): data is MemberGroup[] {
  return (
    Array.isArray(data) &&
    data.every(
      (entry) =>
        isObject(entry) &&
        typeof entry.id === "string" &&
        typeof entry.name === "string",
    )
  );
}

export function isAddedMember(data: unknown): data is AddedMember {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    data.id !== "" &&
    isFee(data.enrolmentFee) &&
    isEnrolmentFeePayment(data.enrolmentFeePayment)
  );
}

export function isMemberRecord(data: unknown): data is MemberRecord {
  return isObject(data) && typeof data.id === "string";
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isMemberSummary(data: unknown): data is MemberSummary {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    data.id !== "" &&
    isTextOrNull(data.cardNumber) &&
    isTextOrNull(data.firstName) &&
    isTextOrNull(data.lastName) &&
    isTextOrNull(data.chineseName) &&
    isTextOrNull(data.ic) &&
    isTextOrNull(data.mobile) &&
    typeof data.memberTypeName === "string" &&
    isTextOrNull(data.expiryDate) &&
    typeof data.expired === "boolean"
  );
}

export function isMemberSearchResult(
  data: unknown,
): data is MemberSearchResult {
  return (
    isObject(data) &&
    typeof data.total === "number" &&
    Number.isInteger(data.total) &&
    Array.isArray(data.members) &&
    data.members.every(isMemberSummary)
  );
}
