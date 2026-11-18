import { act, render, screen, within } from "@testing-library/react";
import { describe, expect, test } from "vitest";
import FindingsList from "./FindingsList";
import { changeReportLanguage } from "../i18n";

// Verify presentation independently of the rules that generate findings.
describe("FindingsList", () => {
  test("translates form findings and field categories by rule ID", async () => {
    const formFindings = [
      { ruleId: "FORM-001", type: "Observed" },
      { ruleId: "FORM-002", type: "PotentialIssue" },
      { ruleId: "FORM-003", type: "ManualReviewRequired" },
      { ruleId: "FORM-004", type: "Observed", formFieldCategories: ["Email", "Name"],
        evidence: [{ observationId: "email" }, { observationId: "name" }] },
      { ruleId: "FORM-004", type: "Observed" },
    ];
    render(<FindingsList findings={formFindings.map((finding, index) => ({
      id: index,
      title: "English title from the API",
      description: "English description from the API",
      ...finding,
    }))} />);

    try {
      await act(async () => changeReportLanguage("sv"));
      expect(screen.getByRole("heading", { name: "Formulär hittades" })).toBeVisible();
      expect(screen.getByRole("heading", { name: "Ingen integritetsinformation hittades nära formuläret" })).toBeVisible();
      expect(screen.getByRole("heading", { name: "Oklart om integritetsinformationen gäller formuläret" })).toBeVisible();
      expect(screen.getByText(/2 fält inom följande kategorier: e-postadress och namn/)).toBeVisible();
      expect(screen.getByText(/Fältens tekniska egenskaper tyder på/)).toBeVisible();
      expect(screen.queryByText(/English .* from the API/)).not.toBeInTheDocument();

      await act(async () => changeReportLanguage("en"));
      expect(screen.getByRole("heading", { name: "Form detected" })).toBeVisible();
      expect(screen.getByText(/2 fields into these categories: email address and name/)).toBeVisible();
    } finally {
      await act(async () => changeReportLanguage("en"));
    }
  });

  test("groups findings by type", () => {
    render(
      <FindingsList
        findings={[
          {
            id: "1",
            type: "Observed",
            title: "Policy link detected",
            description: "A policy link was found.",
            evidence: [],
          },
          {
            id: "2",
            type: "PotentialIssue",
            title: "Information may be missing",
            description: "Review the available information.",
            evidence: [],
          },
          {
            id: "3",
            type: "ManualReviewRequired",
            title: "Policy needs review",
            description: "A manual assessment is needed.",
            evidence: [],
          },
        ]}
      />,
    );

    const observed = screen.getByRole("region", { name: "Observed" });
    const potential = screen.getByRole("region", {
      name: "Potential issues",
    });
    const manual = screen.getByRole("region", {
      name: "Manual review required",
    });

    expect(
      within(observed).getByText("Policy link detected"),
    ).toBeInTheDocument();
    expect(
      within(potential).getByText("Information may be missing"),
    ).toBeInTheDocument();
    expect(within(manual).getByText("Policy needs review")).toBeInTheDocument();
    expect(
      within(manual).getByText("A manual assessment is needed."),
    ).toBeInTheDocument();
  });

  test("shows supporting text and a safe source link", () => {
    render(
      <FindingsList
        findings={[
          {
            id: "1",
            type: "Observed",
            title: "Policy link detected",
            description: "A policy link was found.",
            evidence: [
              {
                observationId: "observation-1",
                sourceUrl: "https://example.com/",
                text: "Integritetspolicy",
              },
            ],
          },
        ]}
      />,
    );

    expect(screen.getByText("Integritetspolicy")).toBeInTheDocument();

    const link = screen.getByRole("link", {
      name: "https://example.com/",
    });
    expect(link).toHaveAttribute("href", "https://example.com/");
    expect(link).toHaveAttribute("target", "_blank");
    expect(link).toHaveAttribute("rel", "noopener noreferrer");
  });

  test("explains an empty findings list without claiming compliance", () => {
    render(<FindingsList findings={[]} />);

    expect(
      screen.getByText(/No findings are available for this scan/),
    ).toBeInTheDocument();
    expect(
      screen.getByText(/This does not confirm GDPR compliance/),
    ).toBeInTheDocument();
  });

  test("does not render unsafe source URLs as links", () => {
    render(
      <FindingsList
        findings={[
          {
            id: "1",
            type: "Observed",
            title: "Policy link detected",
            description: "A policy link was found.",
            evidence: [
              {
                observationId: "observation-1",
                sourceUrl: "javascript:alert('unsafe')",
                text: "Integritetspolicy",
              },
            ],
          },
        ]}
      />,
    );

    expect(screen.getByText("Integritetspolicy")).toBeInTheDocument();
    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  });

  test("shows unknown finding types under Other findings", () => {
    render(
      <FindingsList
        findings={[
          {
            id: "unknown-1",
            type: "FutureType",
            title: "Additional observation",
            description: "This finding should remain visible.",
            evidence: [],
          },
        ]}
      />,
    );

    const group = screen.getByRole("region", {
      name: "Other findings",
    });

    expect(
      within(group).getByText("Additional observation"),
    ).toBeInTheDocument();

    expect(
      within(group).getByText("This finding should remain visible."),
    ).toBeInTheDocument();
  });
});
