import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test, vi } from "vitest";
import { changeReportLanguage } from "../i18n";
import PrivacyPolicyInfo from "./PrivacyPolicyInfo";
import FormInfo from "./FormInfo";
import CookieBannerInfo from "./CookieBannerInfo";
import CookiesInfo from "./CookiesInfo";
import ExternalConnectionsInfo from "./ExternalConnectionsInfo";

test.each([
  [FormInfo, "About forms", "What should be checked in forms?", "Vad bör kontrolleras i formulär?",
    "GDPR: Articles 5, 6 and 13", "GDPR: Artikel 5, 6 och 13"],
  [ExternalConnectionsInfo, "About external connections", "What rules apply to external connections?", "Vad gäller för externa anslutningar?",
    "GDPR: Article 6, Articles 13–14 and Chapter V", "GDPR: Artikel 6, 13–14 och kapitel V"],
  [PrivacyPolicyInfo, "Why is this needed?", "Why is a privacy policy needed?", "Varför behövs en integritetspolicy?",
    "Read GDPR Articles 12–14 on EUR-Lex", "Läs GDPR artikel 12–14 på EUR-Lex"],
  [CookiesInfo, "About cookies", "What are cookies used for?", "Vad används cookies till?",
    "GDPR: Articles 5, 6 and 13", "GDPR: Artikel 5, 6 och 13"],
  [CookieBannerInfo, "About the cookie banner", "Why is a clear cookie choice needed?", "Varför behövs ett tydligt cookieval?",
    "GDPR: Consent, Articles 4(11) and 7", "GDPR: Samtycke, artikel 4.11 och 7"],
])("opens %s legal information on demand, updates its source language and restores focus", async (Component, label, title, swedishTitle, law, swedishLaw) => {
  render(<Component />);
  const trigger = screen.getByRole("button", { name: label });
  const dialog = screen.getByRole("dialog", { hidden: true });
  dialog.showModal = vi.fn(() => dialog.setAttribute("open", ""));
  dialog.close = vi.fn(() => {
    dialog.removeAttribute("open");
    fireEvent(dialog, new Event("close"));
  });
  expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  fireEvent.click(trigger);
  expect(screen.getByRole("dialog", { name: title })).toBeVisible();
  const content = within(dialog);
  expect(content.getAllByRole("listitem")).toHaveLength(Component === PrivacyPolicyInfo ? 5 : 4);
  expect(content.getByRole("link", { name: law }))
    .toHaveAttribute("href", "https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX%3A32016R0679");
  await act(() => changeReportLanguage("sv"));
  expect(screen.getByRole("dialog", { name: swedishTitle })).toBeVisible();
  expect(content.getByRole("link", { name: swedishLaw }))
    .toHaveAttribute("href", "https://eur-lex.europa.eu/legal-content/SV/TXT/?uri=CELEX%3A32016R0679");
  for (const link of content.getAllByRole("link")) {
    expect(link).toHaveAttribute("rel", "noopener noreferrer");
  }
  if (Component === CookieBannerInfo || Component === ExternalConnectionsInfo || Component === CookiesInfo) {
    expect(content.getByRole("link", { name: "PTS: Vägledning om kakor" }))
      .toHaveAttribute("href", "https://pts.se/internet-och-telefoni/kakor-cookies");
  }
  fireEvent.click(content.getByRole("button", { name: "Stäng" }));
  expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
  expect(trigger).toHaveFocus();
});
