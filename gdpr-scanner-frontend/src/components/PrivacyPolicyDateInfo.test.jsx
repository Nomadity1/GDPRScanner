import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { changeReportLanguage } from "../i18n";
import PrivacyPolicyResult from "./PrivacyPolicyResult";

test.each(["NotFound", "Found", "ManualReviewRequired"])(
  "explains the date/version check and preserves status %s in both languages", async status => {
    const policy = { detectionStatus: "Found", policyUrl: "https://example.com/privacy", analysis: [
      { category: "DateOrVersion", status, evidenceText: status === "Found" ? "Last updated 10 December 2026" : null },
      { category: "LegalBases", status: "NotFound" },
    ] };
    render(<PrivacyPolicyResult policy={policy} />);
    const row = within(screen.getByRole("rowheader", { name: /Date or version/ }).closest("tr"));
    const label = { NotFound: "Not found", Found: "Found", ManualReviewRequired: "Manual review required" }[status];
    const badge = row.getByText(label);
    expect(badge).toHaveAttribute("data-category", "DateOrVersion");
    expect(badge).toHaveAttribute("data-status", status);
    if (status === "Found") expect(row.getByText("✓")).toBeVisible();
    else expect(badge.querySelector(".consent-control-icon")).toBeNull();

    const legalRow = within(screen.getByRole("rowheader", { name: "Legal basis" }).closest("tr"));
    expect(legalRow.getByText("✕")).toBeVisible();
    expect(legalRow.queryByRole("button", { name: "About the date or version" })).not.toBeInTheDocument();
    const trigger = within(row.getByRole("rowheader")).getByRole("button", { name: "About the date or version" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    const dialog = document.getElementById(trigger.getAttribute("aria-controls"));
    dialog.showModal = vi.fn(() => dialog.setAttribute("open", ""));
    dialog.close = vi.fn(() => {
      dialog.removeAttribute("open");
      fireEvent(dialog, new Event("close"));
    });
    fireEvent.click(trigger);
    expect(screen.getByRole("dialog", { name: "Date or version of the privacy policy" })).toBeVisible();
    const info = within(dialog);
    expect(info.getByText(/do not explicitly require a date or version number/)).toBeVisible();
    expect(info.getByText(/does not by itself establish that the policy breaches/)).toBeVisible();
    expect(info.getByRole("link", { name: "GDPR: Articles 12–14" }))
      .toHaveAttribute("href", "https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX%3A32016R0679");
    for (const link of info.getAllByRole("link")) expect(link).toHaveAttribute("rel", "noopener noreferrer");
    await act(() => changeReportLanguage("sv"));
    expect(screen.getByRole("dialog", { name: "Datum eller version i integritetspolicyn" })).toBeVisible();
    expect(info.getByText(/anger inget uttryckligt krav på datum eller versionsnummer/)).toBeVisible();
    expect(info.getByText(/visar inte i sig att policyn bryter mot GDPR/)).toBeVisible();
    expect(info.getByRole("link", { name: "GDPR: Artikel 12–14" }))
      .toHaveAttribute("href", "https://eur-lex.europa.eu/legal-content/SV/TXT/?uri=CELEX%3A32016R0679");
    fireEvent.click(info.getByRole("button", { name: "Stäng" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();
    expect(policy.analysis[0].status).toBe(status);
    if (status === "Found") {
      expect(screen.getByText("Last updated 10 December 2026")).not.toBeVisible();
      fireEvent.click(row.getByRole("button", { name: "Visa detaljer" }));
      expect(screen.getByText("Last updated 10 December 2026")).toBeVisible();
    } else {
      expect(row.queryByRole("button", { name: "Visa detaljer" })).not.toBeInTheDocument();
    }
  },
);
