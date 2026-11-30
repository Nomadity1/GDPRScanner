import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getFormObservations } from "../../api/scanApi";
import { changeReportLanguage } from "../../i18n";
import FormObservationsLoader from "./FormObservationsLoader";

vi.mock("../../api/scanApi");
beforeEach(() => vi.resetAllMocks());

const contact = {
  formId: "contact", pageUrl: "https://example.com/contact", method: "POST",
  privacyInformationCheckCompleted: true, associationIsUnclear: true,
  privacyInformationExcerpt: "Privacy notice in the footer",
  fieldObservations: [{
    formFieldId: "email", fieldName: "contact_email", fieldType: "email",
    category: "Email", isRequired: true,
  }],
};

test("loads a compact overview and translates open details without fetching again", async () => {
  let resolve;
  getFormObservations.mockReturnValue(new Promise(done => { resolve = done; }));
  await changeReportLanguage("sv");
  render(<FormObservationsLoader scanId="one" />);
  expect(screen.getByRole("status")).toHaveTextContent("Laddar formulärresultatet...");
  await act(async () => resolve({ observations: [contact], findings: [] }));

  const card = screen.getByRole("button", { name: "Visa Hittade formulär (1)" });
  expect(card).toHaveAttribute("aria-pressed", "true");
  expect(screen.getByRole("button", { name: "Visa Formulärfält (1)" })).toBeVisible();
  expect(screen.getByRole("button", { name: "Visa Fristående fält (0)" })).toBeVisible();
  expect(screen.getByRole("table", { name: "Identifierade formulär" })).toBeVisible();
  expect(screen.queryByRole("columnheader", { name: "Status" })).not.toBeInTheDocument();
  expect(screen.queryByRole("table", { name: "Identifierade fält" })).not.toBeInTheDocument();
  expect(screen.queryByText("contact_email")).not.toBeInTheDocument();

  fireEvent.click(screen.getByRole("button", { name: "Formulär 1" }));
  const fields = screen.getByRole("table", { name: "Identifierade fält" });
  expect(within(fields).getByTitle("Inmatning är obligatorisk")).toHaveTextContent("Ja");
  expect(screen.getByText(/kopplingen till formuläret är oklar/)).toBeVisible();
  expect(screen.getByRole("link", { name: /Öppna sidan med formuläret/ })).toHaveAttribute("href", contact.pageUrl);
  fireEvent.click(within(fields).getByRole("button", { name: "e-postadress" }));
  expect(screen.getByText("contact_email")).toBeVisible();

  await act(async () => changeReportLanguage("en"));
  expect(screen.getByRole("button", { name: "Show Forms found (1)" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.getByRole("button", { name: "Form 1" })).toHaveAttribute("aria-expanded", "true");
  expect(screen.getByRole("button", { name: "email address" })).toHaveAttribute("aria-expanded", "true");
  expect(screen.getByTitle("Input required")).toHaveTextContent("Yes");
  expect(getFormObservations).toHaveBeenCalledTimes(1);
});

test.each([
  [404, "Skanningen kunde inte hittas."],
  [500, "Det gick inte att ladda formulärresultatet."],
])("shows a Swedish form error for status %s", async (status, message) => {
  getFormObservations.mockRejectedValue(Object.assign(new Error("API error"), { status }));
  await changeReportLanguage("sv");
  render(<FormObservationsLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toHaveTextContent(message);
  expect(screen.queryByRole("group")).not.toBeInTheDocument();
});

test("shows an empty state only for a completed empty result", async () => {
  getFormObservations.mockResolvedValue({ status: "Completed", observations: [], findings: [] });
  render(<FormObservationsLoader scanId="one" />);
  expect(await screen.findByText("No forms were observed.")).toBeVisible();
  expect(screen.getByRole("button", { name: "Show Forms found (0)" })).toBeVisible();
  expect(screen.queryByRole("table")).not.toBeInTheDocument();
});

test("treats malformed results as an error instead of reporting absent forms", async () => {
  getFormObservations.mockResolvedValue({ observations: [] });
  render(<FormObservationsLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toBeVisible();
  expect(screen.queryByText("No forms were observed.")).not.toBeInTheDocument();
});

test("ignores obsolete scans, aborts requests and resets the selected view for a new scan", async () => {
  let resolveFirst;
  getFormObservations.mockReturnValueOnce(new Promise(done => { resolveFirst = done; }));
  getFormObservations.mockResolvedValueOnce({ observations: [contact], findings: [] });
  getFormObservations.mockResolvedValueOnce({ observations: [contact], findings: [] });
  const { rerender, unmount } = render(<FormObservationsLoader scanId="one" />);
  const firstSignal = getFormObservations.mock.calls[0][1];

  rerender(<FormObservationsLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  fireEvent.click(await screen.findByRole("button", { name: "Show Form fields (1)" }));
  await act(async () => resolveFirst({ observations: [], findings: [] }));
  expect(screen.getByRole("table", { name: "Identified fields" })).toBeVisible();

  rerender(<FormObservationsLoader scanId="three" />);
  expect(await screen.findByRole("button", { name: "Show Forms found (1)" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.queryByRole("table", { name: "Identified fields" })).not.toBeInTheDocument();
  const currentSignal = getFormObservations.mock.calls[2][1];
  unmount();
  expect(currentSignal.aborted).toBe(true);
});
