import { act, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../../i18n";
import FormAssessment from "./FormAssessment";
import FormFields from "./FormFields";

test.each([
  ["sv", "Inmatning är obligatorisk", "Ingen kravmarkering hittades. Formulärets skript kan ändå kräva inmatning.", "Det saknas underlag om fältet är obligatoriskt."],
  ["en", "Input required", "No required-field marker was found. The form’s scripts may still require input.", "There is no evidence about whether this field is required."],
])("distinguishes required, optional and missing evidence in %s", async (language, required, optional, unknown) => {
  await act(async () => changeReportLanguage(language));
  render(<FormFields fields={[
    { formFieldId: "required", fieldName: "email", isRequired: true },
    { formFieldId: "optional", fieldName: "phone", isRequired: false },
    { formFieldId: "legacy", fieldName: "message" },
  ]} />);
  expect(screen.getByTitle(required)).toBeVisible();
  expect(screen.getByTitle(optional)).toBeVisible();
  expect(screen.getByTitle(unknown)).toBeVisible();
});

test.each([
  ["sv", {}, /har inte kontrollerats/],
  ["en", {}, /has not been checked/],
  ["sv", { privacyInformationCheckCompleted: false }, /har inte kontrollerats/],
  ["en", { privacyInformationCheckCompleted: true }, /No privacy information was found inside the form/],
  ["sv", { privacyInformationCheckCompleted: true }, /Ingen integritetsinformation hittades i formuläret/],
  ["sv", { privacyInformationCheckCompleted: true, associationIsUnclear: true }, /kopplingen till formuläret är oklar/],
  ["en", { privacyInformationCheckCompleted: true, associationIsUnclear: true }, /association with this form is unclear/],
  ["sv", { privacyInformationCheckCompleted: true, privacyLinkFound: true }, /Innehållet behöver granskas/],
  ["en", { privacyInformationCheckCompleted: true, privacyTextFound: true }, /Its content still needs review/],
])("shows the actual privacy check state in %s", async (language, form, message) => {
  await act(async () => changeReportLanguage(language));
  render(<FormAssessment form={{ formId: "contact", ...form }} />);
  expect(screen.getByText(message)).toBeVisible();
  expect(screen.queryByText("–")).not.toBeInTheDocument();
});

test("shows one privacy assessment with expandable evidence while preserving other findings", async () => {
  render(<FormAssessment form={{
    formId: "contact",
    privacyInformationCheckCompleted: true,
    associationIsUnclear: true,
    privacyInformationUrl: "https://example.com/privacy",
    privacyInformationExcerpt: "Privacy policy in the footer",
  }} findings={[
    { id: "ambiguous", ruleId: "FORM-003", evidence: [{ observationId: "contact" }] },
    { id: "personal", ruleId: "FORM-004", evidence: [{ observationId: "contact" }] },
    { id: "another-form", ruleId: "FORM-005", evidence: [{ observationId: "other" }] },
  ]} />);
  const list = screen.getByRole("list");
  expect(within(list).getAllByRole("listitem")).toHaveLength(2);
  expect(screen.getByText(/association with this form is unclear/)).toBeVisible();
  const summary = screen.getByText("Show privacy check evidence");
  expect(summary.closest("details")).not.toHaveAttribute("open");
  await act(async () => summary.click());
  expect(screen.getByText("Privacy policy in the footer")).toBeVisible();
  expect(screen.getByRole("link", { name: "Open the observed privacy link" })).toHaveAttribute("href", "https://example.com/privacy");
});

test("does not render unsafe privacy evidence links or interpret standalone fields as checked", () => {
  render(<FormAssessment form={{
    formId: "standalone",
    isStandalone: true,
    privacyInformationUrl: "javascript:alert(1)",
  }} />);
  expect(screen.getByText("No further assessment is available for these fields.")).toBeVisible();
  expect(screen.queryByRole("link")).not.toBeInTheDocument();
  expect(screen.queryByText(/has not been checked/)).not.toBeInTheDocument();
});
