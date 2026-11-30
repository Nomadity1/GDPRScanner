import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import FormObservations from "./FormObservations";

const contact = {
  formId: "contact", pageUrl: "https://example.com/contact", method: "POST",
  privacyInformationCheckCompleted: true, associationIsUnclear: true,
  privacyInformationExcerpt: "Privacy notice in the footer",
  fieldObservations: [
    { formFieldId: "name", label: "Your name", fieldName: "user_name", category: "Name", fieldType: "text", isRequired: true },
    { formFieldId: "email", category: "Email", fieldType: "email", isRequired: true },
    { formFieldId: "phone", category: "Phone", fieldType: "tel", isRequired: true },
    { formFieldId: "city", label: "Ort", fieldName: "ort", category: "Address", fieldType: "text", isRequired: true },
    { formFieldId: "message", category: "FreeText", fieldType: "textarea", isRequired: false },
    { formFieldId: "technical", fieldName: "fusion-form-recaptcha-response", category: "Unknown", fieldType: "hidden", isRequired: false },
  ],
};
const other = {
  formId: "other", pageUrl: "javascript:alert(1)",
  fieldObservations: [{ formFieldId: "other-email", category: "Email", fieldType: "email" }],
};
const standalone = {
  formId: "standalone", isStandalone: true, pageUrl: "https://example.com/search",
  fieldObservations: Array.from({ length: 81 }, (_, index) => ({
    formFieldId: "s" + index, label: "Observed field " + (index + 1),
    fieldName: "internal_" + index, category: "Unknown",
    fieldType: index < 50 ? "hidden" : index < 55 ? "search" : "text",
    isRequired: false,
  })),
};

test("summary cards count forms, grouped fields and standalone fields separately and toggle closed", () => {
  render(<FormObservations observations={[contact, other, standalone]} />);
  expect(screen.getByRole("button", { name: "Show Forms found (2)" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.getByRole("button", { name: "Show Form fields (7)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Standalone fields (81)" })).toBeVisible();
  expect(screen.getByRole("table", { name: "Identified forms" })).toBeVisible();
  expect(screen.queryByText("fusion-form-recaptcha-response")).not.toBeInTheDocument();
  expect(screen.queryByText("Observed field 1")).not.toBeInTheDocument();

  fireEvent.click(screen.getByRole("button", { name: "Show Forms found (2)" }));
  expect(screen.queryByRole("table")).not.toBeInTheDocument();
  expect(screen.getAllByRole("button").every(button => button.getAttribute("aria-pressed") === "false")).toBe(true);

  fireEvent.click(screen.getByRole("button", { name: "Show Form fields (7)" }));
  const fields = screen.getByRole("table", { name: "Identified fields" });
  expect(within(fields).getAllByRole("row")).toHaveLength(8);
  expect(within(fields).getByRole("columnheader", { name: "Form" })).toBeVisible();
  expect(within(fields).queryByText("Observed field 1")).not.toBeInTheDocument();
});

test("opens one form directly below its overview row and keeps evidence and technical metadata collapsed", () => {
  const findings = [{
    id: "free-text", ruleId: "FORM-005", type: "ManualReviewRequired",
    evidence: [{ observationId: "message" }, { observationId: "technical" }],
  }];
  render(<FormObservations observations={[contact, other]} findings={findings} />);
  const formToggle = screen.getByRole("button", { name: "Form 1" });
  fireEvent.click(formToggle);
  const detail = screen.getByRole("region", { name: "Details for form 1" });
  const expanded = detail.closest("tr");
  expect(expanded.previousElementSibling).toBe(formToggle.closest("tr"));
  expect(expanded.firstElementChild).toHaveAttribute("colspan", "3");
  expect(formToggle).toHaveAttribute("aria-controls", detail.id);
  expect(within(detail).getByRole("table", { name: "Identified fields" })).toBeVisible();
  expect(within(detail).getByText(/Possible data according to the field classification/)).toHaveTextContent("email address");
  expect(within(detail).getByText(/association with this form is unclear/)).toBeVisible();
  expect(within(detail).getByRole("link", { name: /Open the page with the form/ })).toHaveAttribute("href", contact.pageUrl);
  const evidence = within(detail).getByText("Show privacy check evidence");
  expect(evidence.closest("details")).not.toHaveAttribute("open");
  expect(within(detail).getByText("POST")).not.toBeVisible();
  expect(within(detail).getByText(/contains 2 field/)).not.toBeVisible();
  fireEvent.click(evidence);
  expect(within(detail).getByText("Privacy notice in the footer")).toBeVisible();

  fireEvent.click(screen.getByRole("button", { name: "Form 2" }));
  expect(screen.queryByRole("region", { name: "Details for form 1" })).not.toBeInTheDocument();
  const second = screen.getByRole("region", { name: "Details for form 2" });
  expect(within(second).getByText("Privacy information for this form has not been checked.")).toBeVisible();
  expect(within(second).queryByRole("link")).not.toBeInTheDocument();
  fireEvent.click(screen.getByRole("button", { name: "Form 2" }));
  expect(screen.queryByRole("region", { name: "Details for form 2" })).not.toBeInTheDocument();
});

test("shows required state and existing categories without inventing a technical classification", () => {
  render(<FormObservations observations={[contact]} />);
  fireEvent.click(screen.getByRole("button", { name: "Form 1" }));
  const fields = screen.getByRole("table", { name: "Identified fields" });
  expect(within(fields).getAllByText("Personal data indicator")).toHaveLength(4);
  expect(within(fields).getByText("May contain personal data")).toBeVisible();
  expect(within(fields).getByText("Not classified")).toBeVisible();
  expect(within(fields).getAllByText("Yes")).toHaveLength(4);
  expect(within(fields).getAllByText("Not marked")).toHaveLength(2);
  const city = within(fields).getByRole("button", { name: "Ort" });
  fireEvent.click(city);
  const cityDetail = screen.getByRole("region", { name: "Evidence for Ort" });
  expect(within(cityDetail).getByText("address")).toBeVisible();

  fireEvent.click(within(fields).getByRole("button", { name: "Hidden field (HTML)" }));
  expect(screen.queryByRole("region", { name: "Evidence for Ort" })).not.toBeInTheDocument();
  expect(screen.getByText("fusion-form-recaptcha-response")).toBeVisible();
  expect(screen.getByRole("region", { name: "Evidence for Hidden field (HTML)" }).closest("td")).toHaveAttribute("colspan", "3");
  expect(screen.queryByText("Technical reCAPTCHA field")).not.toBeInTheDocument();
});

test("keeps large standalone lists separate, paginated, and honest about visibility", () => {
  render(<FormObservations observations={[contact, standalone]} />);
  fireEvent.click(screen.getByRole("button", { name: "Show Standalone fields (81)" }));
  expect(screen.queryByRole("table", { name: "Identified forms" })).not.toBeInTheDocument();
  expect(screen.getByText(/has not checked visibility/)).toBeVisible();
  expect(screen.getByText("50 with HTML type hidden")).toBeVisible();
  expect(screen.getByText("5 with HTML type search")).toBeVisible();
  const table = screen.getByRole("table", { name: "Identified fields" });
  expect(within(table).getAllByRole("row")).toHaveLength(21);
  expect(screen.getByText("Showing 1–20 of 81 fields")).toBeVisible();
  const first = screen.getByRole("button", { name: "Observed field 1" });
  fireEvent.click(first);
  expect(screen.getByText("internal_0")).toBeVisible();
  expect(screen.getByRole("link", { name: /Open the page/ })).toHaveAttribute("href", standalone.pageUrl);
  fireEvent.click(screen.getByRole("button", { name: "Next" }));
  expect(screen.queryByText("internal_0")).not.toBeInTheDocument();
  expect(screen.queryByRole("button", { name: "Observed field 1" })).not.toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Observed field 21" })).toHaveAttribute("aria-expanded", "false");
  expect(screen.getByText("Showing 21–40 of 81 fields")).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Previous" }));
  expect(screen.getByRole("button", { name: "Observed field 1" })).toHaveAttribute("aria-expanded", "false");
});
