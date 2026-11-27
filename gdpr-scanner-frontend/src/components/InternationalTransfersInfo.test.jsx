import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { changeReportLanguage } from "../i18n";
import PrivacyPolicyResult from "./PrivacyPolicyResult";

test.each(["Found", "ManualReviewRequired", "NotFound"])(
  "explains transfer status %s on demand without changing the assessment", async status => {
    render(<PrivacyPolicyResult policy={{ detectionStatus: "Found", analysis: [
      { category: "InternationalTransfers", status },
      { category: "LegalBases", status: "NotFound" },
    ] }} />);
    const row = within(screen.getByRole("rowheader", { name: /Transfers outside the EU\/EEA/ }).closest("tr"));
    const trigger = row.getByRole("button", { name: "About the check for transfers outside the EU/EEA" });
    const expectedStatus = status === "Found" ? "Found" : "ManualReviewRequired";
    expect(row.getByText(status === "Found" ? "Information identified" : "Needs assessment"))
      .toHaveAttribute("data-status", expectedStatus);
    const legalRow = within(screen.getByRole("rowheader", { name: "Legal basis" }).closest("tr"));
    expect(legalRow.queryByRole("button", { name: /About the check/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    const dialog = document.getElementById(trigger.getAttribute("aria-controls"));
    dialog.showModal = vi.fn(() => dialog.setAttribute("open", ""));
    dialog.close = vi.fn(() => {
      dialog.removeAttribute("open");
      fireEvent(dialog, new Event("close"));
    });
    fireEvent.click(trigger);
    expect(screen.getByRole("dialog", { name: "Transfers outside the EU/EEA" })).toBeVisible();
    const info = within(dialog);
    expect(info.getByText(/may also state that no transfers occur/)).toBeVisible();
    expect(info.getByText(/No match does not automatically mean something is wrong/)).toBeVisible();
    expect(info.getByRole("link", { name: "GDPR: Articles 13–14 and Chapter V" }))
      .toHaveAttribute("href", "https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX%3A32016R0679");
    await act(() => changeReportLanguage("sv"));
    expect(screen.getByRole("dialog", { name: "Överföringar utanför EU/EES" })).toBeVisible();
    expect(info.getByText(/kan också säga att inga överföringar sker/)).toBeVisible();
    expect(info.getByRole("link", { name: "GDPR: Artikel 13–14 och kapitel V" }))
      .toHaveAttribute("href", "https://eur-lex.europa.eu/legal-content/SV/TXT/?uri=CELEX%3A32016R0679");
    fireEvent.click(info.getByRole("button", { name: "Stäng" }));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();
    expect(row.getByText(status === "Found" ? "Information hittades" : "Behöver bedömas"))
      .toHaveAttribute("data-status", expectedStatus);
  }
);
