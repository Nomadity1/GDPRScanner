import { act, render, screen } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getCookieObservations, getFormObservations, getNetworkObservations } from "../api/scanApi";
import { changeReportLanguage } from "../i18n";
import ObservationResultsLoader from "./ObservationResultsLoader";

vi.mock("../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("translates form results without fetching them again when the language changes", async () => {
  let resolve;
  getFormObservations.mockReturnValue(new Promise(done => { resolve = done; }));
  changeReportLanguage("sv");

  try {
    render(<ObservationResultsLoader scanId="one" kind="forms" />);
    expect(screen.getByRole("status")).toHaveTextContent("Laddar formulärresultatet...");
    await act(async () => resolve({
      observations: [{ formId: "contact", action: "/kontakt", method: "POST" }],
    }));

    expect(screen.getByRole("heading", { name: "Formulär" })).toBeVisible();
    expect(screen.getByText("Formulär 1")).toBeVisible();
    expect(screen.getByRole("listitem")).toHaveTextContent("Skickas till: /kontakt — Metod: POST");

    await act(async () => changeReportLanguage("en"));
    expect(screen.getByText("Form 1")).toBeVisible();
    expect(screen.getByRole("listitem")).toHaveTextContent("Submits to: /kontakt — Method: POST");
    expect(getFormObservations).toHaveBeenCalledTimes(1);
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

test.each([
  [404, "Skanningen kunde inte hittas."],
  [500, "Det gick inte att ladda formulärresultatet."],
])("shows a Swedish form error for status %s", async (status, message) => {
  getFormObservations.mockRejectedValue(Object.assign(new Error("API error"), { status }));
  changeReportLanguage("sv");

  try {
    render(<ObservationResultsLoader scanId="one" kind="forms" />);
    expect(await screen.findByRole("alert")).toHaveTextContent(message);
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

test("shows a Swedish empty state for a successful scan with no forms", async () => {
  getFormObservations.mockResolvedValue({ observations: [] });
  changeReportLanguage("sv");

  try {
    render(<ObservationResultsLoader scanId="one" kind="forms" />);
    expect(await screen.findByText("Inga formulär hittades.")).toBeVisible();
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

const types = [
  { kind: "cookies", api: getCookieObservations, title: "Cookies", empty: "No cookies were observed.", observation: { id: "cookie", name: "analytics-cookie", domain: "example.com", consentState: "BeforeConsent" }, evidence: "analytics-cookie" },
  { kind: "network", api: getNetworkObservations, title: "Network requests", empty: "No network requests were observed.", observation: { id: "request", domain: "tracker.example.com", resourceType: "script", consentState: "BeforeConsent" }, evidence: "tracker.example.com" },
];

for (const { kind, api, title, empty, observation, evidence } of types) {
  test(`${kind}: loads API evidence in the baseline measurement`, async () => {
    let resolve;
    api.mockReturnValue(new Promise((done) => { resolve = done; }));
    render(<ObservationResultsLoader scanId="one" kind={kind} />);
    expect(screen.getByRole("status")).toHaveTextContent(`Loading ${title.toLowerCase()}...`);
    expect(screen.queryByText(empty)).not.toBeInTheDocument();
    await act(async () => resolve({ observations: [observation] }));
    if (kind === "network") {
      expect(screen.getByRole("heading", { name: "Network requests — Before consent" })).toBeVisible();
      expect(screen.getByText(`${evidence} · 1 request`)).toBeInTheDocument();
    } else {
      expect(screen.getByText(evidence)).toBeInTheDocument();
      expect(screen.getByText("Before consent")).toBeInTheDocument();
    }
    expect(api).toHaveBeenCalledWith("one", expect.any(AbortSignal));
  });

  test(`${kind}: shows an empty message only for a successfully loaded empty array`, async () => {
    api.mockResolvedValue({ observations: [] });
    render(<ObservationResultsLoader scanId="one" kind={kind} />);
    expect(await screen.findByText(empty)).toBeInTheDocument();
  });

  test(`${kind}: errors do not masquerade as empty observations`, async () => {
    api.mockRejectedValue(new Error("The scan could not be found."));
    render(<ObservationResultsLoader scanId="one" kind={kind} />);
    expect(await screen.findByRole("alert")).toHaveTextContent("The scan could not be found.");
    expect(screen.queryByText(empty)).not.toBeInTheDocument();
  });

  test(`${kind}: ignores the previous scan and cancels on unmount`, async () => {
    let resolveFirst;
    api.mockReturnValueOnce(new Promise((resolve) => { resolveFirst = resolve; }));
    api.mockResolvedValueOnce({ observations: [] });
    const { rerender, unmount } = render(<ObservationResultsLoader scanId="one" kind={kind} />);
    const firstSignal = api.mock.calls[0][1];
    rerender(<ObservationResultsLoader scanId="two" kind={kind} />);
    expect(firstSignal.aborted).toBe(true);
    expect(await screen.findByText(empty)).toBeInTheDocument();
    await act(async () => resolveFirst({ observations: [observation] }));
    expect(screen.queryByText(evidence)).not.toBeInTheDocument();
    const currentSignal = api.mock.calls[1][1];
    unmount();
    expect(currentSignal.aborted).toBe(true);
  });

  test(`${kind}: malformed data is not an empty measurement`, async () => {
    api.mockResolvedValue({});
    render(<ObservationResultsLoader scanId="one" kind={kind} />);
    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(screen.queryByText(empty)).not.toBeInTheDocument();
  });
}
