import { joinList, missingPasswordRules } from "./password-rules";

export { passwordMinLength } from "./password-rules";

/**
 * Sign-up rules, shared by the form (instant feedback in the browser) and the server action (the check that counts).
 * The API applies the same rules again; messages match its wording.
 */

export const registerFields = ["firstName", "lastName", "email", "password", "confirmPassword"] as const;
export type RegisterField = (typeof registerFields)[number];
export type RegisterValues = Record<RegisterField, string>;
export type RegisterErrors = Partial<Record<RegisterField, string>>;

export const nameMaxLength = 50;
export const emailMaxLength = 256;

// One plain address with a dot in the domain (the API does the strict check).
const emailPattern = /^[^\s@<>(),;:"]+@[^\s@<>(),;:".]+(\.[^\s@<>(),;:".]+)+$/;

function requiredName(value: string, label: string): string | undefined {
  const name = value.trim();
  if (!name) return `Enter your ${label}.`;
  if (name.length > nameMaxLength) return `Your ${label} can be at most ${nameMaxLength} characters.`;
  return undefined;
}

/** The error for one field (undefined when it's fine). Confirm password depends on the password. */
export function validateRegisterField(field: RegisterField, values: RegisterValues): string | undefined {
  switch (field) {
    case "firstName":
      return requiredName(values.firstName, "first name");
    case "lastName":
      return requiredName(values.lastName, "last name");
    case "email": {
      const email = values.email.trim();
      if (!email) return "Enter your email address.";
      if (email.length > emailMaxLength || !emailPattern.test(email)) return "Enter a valid email address, like name@example.com.";
      return undefined;
    }
    case "password": {
      if (!values.password) return "Enter a password.";
      const missing = missingPasswordRules(values.password);
      return missing.length > 0 ? `Your password needs ${joinList(missing)}.` : undefined;
    }
    case "confirmPassword":
      if (!values.confirmPassword) return "Confirm your password.";
      if (values.confirmPassword !== values.password) return "The passwords don't match.";
      return undefined;
  }
}

/** Every field's error at once. */
export function validateRegister(values: RegisterValues): RegisterErrors {
  const errors: RegisterErrors = {};
  for (const field of registerFields) {
    const error = validateRegisterField(field, values);
    if (error) errors[field] = error;
  }
  return errors;
}

export function registerValuesFrom(form: FormData | HTMLFormElement): RegisterValues {
  const data = form instanceof FormData ? form : new FormData(form);
  const read = (name: RegisterField) => String(data.get(name) ?? "");
  return {
    firstName: read("firstName"),
    lastName: read("lastName"),
    email: read("email"),
    password: read("password"),
    confirmPassword: read("confirmPassword"),
  };
}
