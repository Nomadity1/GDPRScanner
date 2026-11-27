import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../../i18n";
import FormObservations from "./FormObservations";

const form = {
  formId: "contact", pageUrl: "https://example.com/generic",
  fieldObservations: [{ formFieldId: "email", category: "Email", fieldType: "email", isRequired: true }],
};

test.each([
  ["sv", "Visa Kontakta oss (formulär 1)", "Troligen Kontaktformulär"],
  ["en", "Show Kontakta oss (form 1)", "Likely Contact form"],
])("keeps the observed name and translates only the likely function in %s", async (language, toggle, purpose) => {
  await act(() => changeReportLanguage(language));
  render(<FormObservations observations={[{
    ...form, identification: {
      name: "Kontakta oss", nameSource: "AriaLabel",
      purpose: "Contact", purposeSource: "Name", evidence: "Kontakta oss",
    },
  }]} />);
  expect(screen.getByRole("button", { name: toggle })).toHaveTextContent("Kontakta oss");
  expect(screen.getByText(purpose)).toBeVisible();
  expect(screen.queryByRole("button", { name: language === "sv" ? "Formulär 1" : "Form 1" })).not.toBeInTheDocument();
});

test.each([
  ["sv", "Troligen Nyhetsbrev", "Hur identifierades formuläret?", "Länktext från en annan skannad sida"],
  ["en", "Likely Newsletter subscription", "How was the form identified?", "Link text from another scanned page"],
])("marks inferred names as likely and keeps their evidence in technical details in %s", async (language, name, heading, source) => {
  await act(() => changeReportLanguage(language));
  render(<FormObservations observations={[{
    ...form, identification: { purpose: "Newsletter", purposeSource: "NavigationLink", evidence: "Subscribe to updates" },
  }]} />);
  const toggle = screen.getByRole("button", { name: new RegExp(name) });
  expect(toggle).toHaveTextContent(name);
  expect(screen.queryByText("Subscribe to updates")).not.toBeInTheDocument();
  fireEvent.click(toggle);
  const technical = screen.getByText(language === "sv" ? "Tekniska detaljer" : "Technical details");
  expect(screen.getByRole("heading", { name: heading, hidden: true })).not.toBeVisible();
  fireEvent.click(technical);
  expect(screen.getByRole("heading", { name: heading })).toBeVisible();
  expect(screen.getByText(source)).toBeVisible();
  expect(screen.getByText("Subscribe to updates")).toBeVisible();

  fireEvent.click(screen.getByRole("button", { name: language === "sv" ? "Visa Formulärfält (1)" : "Show Form fields (1)" }));
  const fields = screen.getByRole("table", { name: language === "sv" ? "Identifierade fält" : "Identified fields" });
  expect(within(fields).getByText(name)).toBeVisible();
});

test.each([undefined, {}, { purpose: "Unrecognised" }, { purposeSource: "ConflictingEvidence", evidence: "Contact us | Subscribe" }])(
  "uses a numbered fallback when evidence is missing or conflicting (%j)", identification => {
    render(<FormObservations observations={[{ ...form, identification }]} />);
    expect(screen.getByRole("button", { name: "Form 1" })).toBeVisible();
    expect(screen.queryByText(/Likely/)).not.toBeInTheDocument();
  },
);

test("keeps forms with identical observed names individually selectable", () => {
  const identity = { name: "Newsletter", nameSource: "FormHeading", purpose: "Newsletter", purposeSource: "Name" };
  render(<FormObservations observations={[
    { ...form, identification: identity },
    { ...form, formId: "other", identification: identity, fieldObservations: [] },
  ]} />);
  const first = screen.getByRole("button", { name: "Show Newsletter (form 1)" });
  const second = screen.getByRole("button", { name: "Show Newsletter (form 2)" });
  fireEvent.click(first);
  const firstTarget = first.getAttribute("aria-controls");
  fireEvent.click(second);
  expect(first).toHaveAttribute("aria-expanded", "false");
  expect(document.getElementById(firstTarget)).toBeNull();
  expect(second).toHaveAttribute("aria-expanded", "true");
  expect(second.getAttribute("aria-controls")).not.toBe(firstTarget);
});
