export const personalFieldCategories = ["Name", "Email", "Phone", "Address"];

export function formPrivacyState(form) {
  if (form.privacyInformationCheckCompleted !== true) return "notChecked";
  if (form.associationIsUnclear) return "unclear";
  return form.privacyLinkFound || form.privacyTextFound ? "found" : "missing";
}

export function safeFormUrl(value) {
  try {
    const url = new URL(value);
    return ["http:", "https:"].includes(url.protocol) ? url.href : null;
  } catch {
    return null;
  }
}

// Unknown is never inferred to mean hidden, technical, or free of personal data.
export function fieldDisplayName(field, index, t) {
  if (field.label?.trim()) return field.label.trim();
  if (field.fieldType?.toLowerCase() === "hidden") return t("forms.field.hidden");
  if (field.isVisible === false) return t("forms.field.notVisible");
  if (personalFieldCategories.includes(field.category) || field.category === "FreeText") {
    return t("forms.category." + field.category);
  }
  return t("forms.field.numbered", { number: index + 1 });
}

export function fieldRelevance(field) {
  if (personalFieldCategories.includes(field.category)) return "personal";
  return field.category === "FreeText" ? "freeText" : "unknown";
}

const knownFormPurposes = new Set(["Contact", "Newsletter", "Booking", "Ordering", "Search"]);

export function formDisplayName(form, number, t) {
  const name = form.identification?.name?.trim();
  if (name) return name;
  const purpose = form.identification?.purpose;
  return knownFormPurposes.has(purpose)
    ? t("forms.identity.likely", { purpose: t("forms.purpose." + purpose) })
    : t("forms.numbered", { number });
}

export function formPurposeHint(form, t) {
  const name = form.identification?.name?.trim();
  const purpose = form.identification?.purpose;
  if (!name || !knownFormPurposes.has(purpose)) return null;
  const label = t("forms.purpose." + purpose);
  return name.toLocaleLowerCase() === label.toLocaleLowerCase()
    ? null : t("forms.identity.likely", { purpose: label });
}
