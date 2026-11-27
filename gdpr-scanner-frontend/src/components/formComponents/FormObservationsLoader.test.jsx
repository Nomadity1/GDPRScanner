import { act, render, screen, within } from "@testing-library/react";
import { beforeEach, expect, test, vi } from "vitest";
import { getFormObservations } from "../../api/scanApi";
import { changeReportLanguage } from "../../i18n";
import FormObservationsLoader from "./FormObservationsLoader";

vi.mock("../../api/scanApi");
beforeEach(() => vi.resetAllMocks());

test("translates form results without fetching them again when the language changes", async () => {
  let resolve;
  getFormObservations.mockReturnValue(
    new Promise((done) => {
      resolve = done;
    }),
  );
  changeReportLanguage("sv");

  try {
    render(<FormObservationsLoader scanId="one" />);
    expect(screen.getByRole("status")).toHaveTextContent(
      "Laddar formulärresultatet...",
    );
    await act(async () =>
      resolve({
        observations: [
          {
            formId: "contact",
            action: "/kontakt",
            method: "POST",
            pageUrl: "https://example.com/kontakt",
            fieldObservations: [
              {
                formFieldId: "f1",
                fieldName: "email",
                fieldType: "email",
                category: "Email",
                isRequired: true,
              },
            ],
          },
        ],
        findings: [],
      }),
    );

    expect(screen.getByRole("heading", { name: "Formulär" })).toBeVisible();
    expect(screen.getByText("Formulär hittades")).toBeVisible();
    expect(screen.getByRole("columnheader", { name: "Formulärfält" })).toBeVisible();
    expect(screen.getByRole("rowheader", { name: "1" })).toBeVisible();
    expect(
      screen.queryByRole("table", { name: "Fristående inmatningsfält" }),
    ).not.toBeInTheDocument();
    expect(screen.queryByText(/Skickas till/)).not.toBeInTheDocument();
    expect(screen.getByText("e-postadress")).toBeVisible();
    expect(screen.getByText(/Typ: email/)).toBeVisible();
    const summary = screen.getByRole("table", {
      name: "Sammanställning av formulär och fristående fält",
    });
    expect(
      within(summary).getByRole("columnheader", { name: "Status" }),
    ).toBeVisible();
    const formsRow = within(summary).getByRole("row", {
      name: /Antal detekterade formulär/,
    });
    const fieldsRow = within(summary).getByRole("row", {
      name: /Antal detekterade fält i formulär/,
    });
    const standaloneRow = within(summary).getByRole("row", {
      name: /Antal detekterade fristående fält/,
    });
    expect(formsRow).toHaveTextContent("1Antal detekterade formulär");
    expect(within(formsRow).getByText("Formulär hittades")).toHaveAttribute(
      "data-state",
      "Detected",
    );
    expect(fieldsRow).toHaveTextContent("1Antal detekterade fält i formulär");
    expect(within(fieldsRow).getByText("Fält hittades")).toHaveAttribute(
      "data-state",
      "Detected",
    );
    expect(standaloneRow).toHaveTextContent(
      "0Antal detekterade fristående fält",
    );
    expect(
      within(standaloneRow).getByText("Inga fält hittades"),
    ).toHaveAttribute("data-state", "NotDetected");
    expect(screen.getByRole("link", { name: /Öppna sidan/ })).toHaveAttribute(
      "href",
      "https://example.com/kontakt",
    );

    await act(async () => changeReportLanguage("en"));
    expect(screen.getByRole("rowheader", { name: "1" })).toBeVisible();
    expect(screen.getByText("email address")).toBeVisible();
    expect(screen.getByText(/Type: email/)).toBeVisible();
    expect(
      screen.getByText("Forms detected", { selector: ".consent-table-status" }),
    ).toBeVisible();
    const englishSummary = screen.getByRole("table", {
      name: "Form and standalone field summary",
    });
    expect(
      within(englishSummary).getByRole("columnheader", { name: "Status" }),
    ).toBeVisible();
    expect(within(englishSummary).getByText("Fields detected")).toHaveAttribute(
      "data-state",
      "Detected",
    );
    expect(
      within(englishSummary).getByText("No fields detected"),
    ).toHaveAttribute("data-state", "NotDetected");
    expect(getFormObservations).toHaveBeenCalledTimes(1);
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

test("labels observations containing fields outside forms as standalone", async () => {
  changeReportLanguage("sv");
  getFormObservations.mockResolvedValue({
    observations: [
      {
        formId: "standalone",
        isStandalone: true,
        fieldObservations: [
          {
            formFieldId: "search",
            fieldName: "q",
            fieldType: "search",
            category: "Unknown",
          },
        ],
      },
    ],
    findings: [],
  });

  try {
    render(<FormObservationsLoader scanId="standalone" />);

    expect(await screen.findByText("Fristående inmatningsfält")).toBeVisible();
    expect(
      screen.getByRole("table", { name: "Fristående inmatningsfält" }),
    ).toBeVisible();
    expect(
      screen.getByRole("columnheader", { name: "Fristående inmatningsfält" }),
    ).toBeVisible();
    expect(
      screen.queryByRole("table", { name: "Formulär" }),
    ).not.toBeInTheDocument();
    expect(screen.getByText("okänd kategori")).toBeVisible();
    expect(screen.getByText(/Typ: search/)).toBeVisible();
    const summary = screen.getByRole("table", {
      name: "Sammanställning av formulär och fristående fält",
    });
    const formsRow = within(summary).getByRole("row", {
      name: /Antal detekterade formulär/,
    });
    const fieldsRow = within(summary).getByRole("row", {
      name: /Antal detekterade fält i formulär/,
    });
    const standaloneRow = within(summary).getByRole("row", {
      name: /Antal detekterade fristående fält/,
    });
    expect(formsRow).toHaveTextContent("0Antal detekterade formulär");
    expect(
      within(formsRow).getByText("Inga formulär hittades"),
    ).toHaveAttribute("data-state", "NotDetected");
    expect(fieldsRow).toHaveTextContent("0Antal detekterade fält i formulär");
    expect(within(fieldsRow).getByText("Inga fält hittades")).toHaveAttribute(
      "data-state",
      "NotDetected",
    );
    expect(standaloneRow).toHaveTextContent(
      "1Antal detekterade fristående fält",
    );
    expect(within(standaloneRow).getByText("Fält hittades")).toHaveAttribute(
      "data-state",
      "Detected",
    );
  } finally {
    await act(async () => changeReportLanguage("en"));
  }
});

test("separates standalone fields from forms while preserving findings and evidence", async () => {
  getFormObservations.mockResolvedValue({
    observations: [
      {
        formId: "standalone",
        isStandalone: true,
        pageUrl: "https://example.com/search",
        fieldObservations: [
          {
            formFieldId: "search",
            fieldName: "search",
            fieldType: "search",
            category: "Unknown",
          },
        ],
      },
      {
        formId: "contact",
        pageUrl: "https://example.com/contact",
        fieldObservations: [
          {
            formFieldId: "email",
            fieldName: "email",
            fieldType: "email",
            category: "Email",
          },
        ],
      },
      {
        formId: "other-standalone",
        isStandalone: true,
        pageUrl: "javascript:alert(1)",
        fieldObservations: [
          { formFieldId: "query", fieldName: "query", category: "Unknown" },
        ],
      },
    ],
    findings: [
      {
        id: "f4",
        ruleId: "FORM-004",
        type: "Observed",
        evidence: [{ observationId: "search" }],
      },
    ],
  });

  render(<FormObservationsLoader scanId="mixed" />);

  const standaloneTable = await screen.findByRole("table", {
    name: "Standalone input fields",
  });
  expect(
    within(standaloneTable).getByRole("columnheader", {
      name: "Standalone input fields",
    }),
  ).toBeVisible();
  const formTable = screen.getByRole("table", { name: "Forms" });
  expect(within(formTable).getByRole("rowheader", { name: "1" })).toBeVisible();
  expect(within(formTable).getByText("email address")).toBeVisible();
  expect(
    within(formTable).queryByText(/Field: search/),
  ).not.toBeInTheDocument();
  expect(within(standaloneTable).getByText(/Field: search/)).toBeVisible();
  expect(within(standaloneTable).getByText(/Field: query/)).toBeVisible();
  expect(
    within(standaloneTable).queryByText("email address"),
  ).not.toBeInTheDocument();
  expect(
    within(standaloneTable).getByText(
      /found input fields indicating that personal information may be collected/,
    ),
  ).toBeVisible();
  expect(
    within(standaloneTable).getByRole("link", { name: /Open the page/ }),
  ).toHaveAttribute("href", "https://example.com/search");
  expect(
    within(formTable).getByRole("link", { name: /Open the page/ }),
  ).toHaveAttribute("href", "https://example.com/contact");
});

test("shows form findings in the table row of the form they belong to", async () => {
  getFormObservations.mockResolvedValue({
    observations: [
      {
        formId: "contact",
        fieldObservations: [
          { formFieldId: "email", category: "Email" },
          { formFieldId: "a", category: "Unknown" },
          { formFieldId: "b", category: "Unknown" },
        ],
      },
    ],
    findings: [
      {
        id: "f1",
        ruleId: "FORM-001",
        type: "Observed",
        evidence: [{ observationId: "contact" }],
      },
      {
        id: "f4",
        ruleId: "FORM-004",
        type: "Observed",
        evidence: [{ observationId: "email" }],
      },
      {
        id: "f5",
        ruleId: "FORM-005",
        type: "ManualReviewRequired",
        evidence: [{ observationId: "a" }, { observationId: "b" }],
      },
    ],
  });

  render(<FormObservationsLoader scanId="one" />);

  expect(
    await screen.findByText(
      /found input fields indicating that personal information may be collected/,
    ),
  ).toBeVisible();
  expect(
    screen.getByText(
      /contains 2 field\(s\) that could not be assessed.*: unknown category\./,
    ),
  ).toBeVisible();
  expect(
    screen.queryByRole("heading", { name: "Findings" }),
  ).not.toBeInTheDocument();
});

test.each([
  [404, "Skanningen kunde inte hittas."],
  [500, "Det gick inte att ladda formulärresultatet."],
])("shows a Swedish form error for status %s", async (status, message) => {
  getFormObservations.mockRejectedValue(
    Object.assign(new Error("API error"), { status }),
  );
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
  getFormObservations.mockReturnValueOnce(
    new Promise((resolve) => {
      resolveFirst = resolve;
    }),
  );
  getFormObservations.mockResolvedValueOnce({ observations: [], findings: [] });
  const { rerender, unmount } = render(<FormObservationsLoader scanId="one" />);
  const firstSignal = getFormObservations.mock.calls[0][1];

  rerender(<FormObservationsLoader scanId="two" />);
  expect(firstSignal.aborted).toBe(true);
  expect(await screen.findByText("No forms were observed.")).toBeVisible();
  await act(async () =>
    resolveFirst({ observations: [{ formId: "old" }], findings: [] }),
  );
  expect(screen.queryByRole("table")).not.toBeInTheDocument();

  const currentSignal = getFormObservations.mock.calls[1][1];
  unmount();
  expect(currentSignal.aborted).toBe(true);
});
