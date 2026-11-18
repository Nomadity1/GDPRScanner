import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getFormObservations } from "../../api/scanApi";
import { changeReportLanguage } from "../../i18n";
import FormObservationsLoader from "./FormObservationsLoader";

vi.mock("../../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("translates form results without fetching them again when the language changes", async () => {
  let resolve;
  getFormObservations.mockReturnValue(new Promise(done => { resolve = done; }));
  changeReportLanguage("sv");

  try {
    render(<FormObservationsLoader scanId="one" />);
    expect(screen.getByRole("status")).toHaveTextContent("Laddar formulärresultatet...");
    await act(async () => resolve({
      observations: [{
        formId: "contact", action: "/kontakt", method: "POST", pageUrl: "https://example.com/kontakt",
        fieldObservations: [{ formFieldId: "f1", fieldName: "email", category: "Email", isRequired: true }],
      }],
      findings: [],
    }));

    expect(screen.getByRole("heading", { name: "Formulär" })).toBeVisible();
    expect(screen.getByText("Formulär hittades")).toBeVisible();
    expect(screen.getByRole("columnheader", { name: "Fält" })).toBeVisible();
    expect(screen.getByText("Formulär 1")).toBeVisible();
    expect(screen.queryByText(/Skickas till/)).not.toBeInTheDocument();
    expect(screen.getByText("e-postadress")).toBeVisible();
    expect(screen.getByRole("link", { name: /Öppna sidan/ })).toHaveAttribute("href", "https://example.com/kontakt");

    await act(async () => changeReportLanguage("en"));
    expect(screen.getByText("Form 1")).toBeVisible();
    expect(screen.getByText("email address")).toBeVisible();
    expect(screen.getByText("Forms detected")).toBeVisible();
    expect(getFormObservations).toHaveBeenCalledTimes(1);
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

test("shows form findings in the table row of the form they belong to", async () => {
  getFormObservations.mockResolvedValue({
    observations: [{
      formId: "contact",
      fieldObservations: [
        { formFieldId: "email", category: "Email" },
        { formFieldId: "a", category: "Unknown" },
        { formFieldId: "b", category: "Unknown" },
      ],
    }],
    findings: [
      { id: "f1", ruleId: "FORM-001", type: "Observed", evidence: [{ observationId: "contact" }] },
      { id: "f4", ruleId: "FORM-004", type: "Observed", evidence: [{ observationId: "email" }] },
      { id: "f5", ruleId: "FORM-005", type: "ManualReviewRequired", evidence: [{ observationId: "a" }, { observationId: "b" }] },
    ],
  });

  render(<FormObservationsLoader scanId="one" />);

  expect(await screen.findByText(/found input fields indicating that personal information may be collected/)).toBeVisible();
  expect(screen.getByText(/contains 2 field\(s\) that could not be assessed.*: unknown category\./)).toBeVisible();
  expect(screen.queryByRole("heading", { name: "Findings" })).not.toBeInTheDocument();
});

test.each([
  [404, "Skanningen kunde inte hittas."],
  [500, "Det gick inte att ladda formulärresultatet."],
])("shows a Swedish form error for status %s", async (status, message) => {
  getFormObservations.mockRejectedValue(Object.assign(new Error("API error"), { status }));
  changeReportLanguage("sv");

  try {
    render(<FormObservationsLoader scanId="one" />);
    expect(await screen.findByRole("alert")).toHaveTextContent(message);
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

test("shows an empty state only for a successfully loaded empty result", async () => {
  getFormObservations.mockResolvedValue({ observations: [], findings: [] });
  render(<FormObservationsLoader scanId="one" />);
  expect(await screen.findByText("No forms were observed.")).toBeVisible();
  expect(screen.getByText("No forms detected")).toBeVisible();
  expect(screen.queryByRole("table")).not.toBeInTheDocument();
});

test("treats a malformed response as an error, not as no forms", async () => {
  getFormObservations.mockResolvedValue({ observations: [] });
  render(<FormObservationsLoader scanId="one" />);
  expect(await screen.findByRole("alert")).toBeVisible();
  expect(screen.queryByText("No forms were observed.")).not.toBeInTheDocument();
});

test("ignores the previous scan and cancels on unmount", async () => {
  let resolveFirst;
  getFormObservations.mockReturnValueOnce(new Promise(resolve => { resolveFirst = resolve; }));
  getFormObservations.mockResolvedValueOnce({ observations: [], findings: [] });
  const { rerender, unmount } = render(<FormObservationsLoader scanId="one" />);
  const firstSignal = getFormObservations.mock.calls[0][1];

  rerender(<FormObservationsLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  expect(await screen.findByText("No forms were observed.")).toBeVisible();
  await act(async () => resolveFirst({ observations: [{ formId: "old" }], findings: [] }));
  expect(screen.queryByRole("table")).not.toBeInTheDocument();

  const currentSignal = getFormObservations.mock.calls[1][1];
  unmount();
  expect(currentSignal.aborted).toBe(true);
});
