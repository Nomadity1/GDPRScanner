import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../../i18n";
import FormFields from "./FormFields";

test.each([
  ["sv", "Ja", "Inte markerat", "Dolt vid skanningen", "Krav i formulärets lokala konfiguration"],
  ["en", "Yes", "Not marked", "Hidden during the scan", "Requirement in the form's local configuration"],
])("distinguishes requirements and hidden fields with localised evidence in %s", async (language, yes, notMarked, hidden, source) => {
  await act(() => changeReportLanguage(language));
  render(<FormFields fields={[
    { formFieldId: "email", label: "E-mail", category: "Email", isRequired: true, requiredSource: "AriaRequired", isVisible: true },
    { formFieldId: "consent", label: "Jag samtycker", category: "Unknown", isRequired: true, requiredSource: "FormConfiguration", isVisible: true },
    { formFieldId: "extra", fieldType: "text", category: "Unknown", isRequired: false, isVisible: false },
  ]} />);
  const table = screen.getByRole("table");
  expect(within(table).getAllByText(yes)).toHaveLength(2);
  expect(within(table).getByText(notMarked)).toBeVisible();
  expect(within(table).getByRole("button", { name: hidden })).toBeVisible();
  expect(within(table).queryByText(language === "sv" ? "Nej" : "No")).not.toBeInTheDocument();
  fireEvent.click(within(table).getByRole("button", { name: "Jag samtycker" }));
  expect(screen.getByText(source)).toBeVisible();
  expect(screen.queryByText("FormConfiguration")).not.toBeInTheDocument();
});

test.each([
  ["sv", "Ett val i gruppen krävs"],
  ["en", "A choice in the group is required"],
])("does not present every checkbox in a required group as individually mandatory in %s", async (language, group) => {
  await act(() => changeReportLanguage(language));
  render(<FormFields fields={[
    { formFieldId: "one", label: "Email", isRequired: true, requiredScope: "Group", requiredSource: "FormConfiguration" },
    { formFieldId: "two", label: "Phone", isRequired: true, requiredScope: "Group", requiredSource: "FormConfiguration" },
  ]} />);
  expect(screen.getAllByText(group)).toHaveLength(2);
  expect(screen.queryByText(language === "sv" ? "Ja" : "Yes")).not.toBeInTheDocument();
});
