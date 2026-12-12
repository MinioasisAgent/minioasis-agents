/**
 * The label of each patron field, as the patron's page, Add patron, and the
 * advanced search of the patrons list show it, so that a label that a brief
 * renames is renamed everywhere (brief 025, part 2, step 6).
 */
export const patronLabels = {
  card: "Card",
  firstName: "First name",
  lastName: "Last name",
  chineseName: "Chinese name",
  gender: "Gender",
  ic: "IC",
  mobile: "Mobile",
  email: "Email",
  patronType: "Patron type",
  group: "Group",
  // Brief 024 renamed the two dates.
  dateEnrolled: "Registration date",
  expiryDate: "Expiration date",
  addressLine1: "Address 1",
  addressLine2: "Address 2",
  city: "City",
  state: "State",
  postcode: "Postcode",
  country: "Country",
  note: "Note",
} as const;
