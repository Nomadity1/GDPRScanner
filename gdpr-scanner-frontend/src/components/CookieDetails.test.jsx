import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../i18n";
import CookieDetails from "./CookieDetails";

const cookie = {
  id: "consent", name: "CookieConsent", domain: "example.com", consentState: "Rejected",
  partyType: "FirstParty", path: "/account", secure: true, httpOnly: false, sameSite: "Lax", expiresAtUtc: null,
  assessment: {
    purpose: "unknown", kind: "manualReview", reasonCode: "registryHint",
    label: "Possible purpose · Manual review",
    reason: "The registry suggests a purpose. Verify how this cookie is used.",
    catalogHint: { category: "Functional", service: "Example service", domainMatched: false,
      sourceUrl: "https://github.com/jkwakman/Open-Cookie-Database" },
  },
};

test("shows a Swedish explanation and functional category before technical metadata", async () => {
  await changeReportLanguage("sv");
  render(<CookieDetails cookie={cookie} />);
  fireEvent.click(screen.getByText("CookieConsent").closest("summary"));
  const explanation = screen.getByText("Registret klassificerar cookien som funktionell, men skannern kan inte avgöra om den är nödvändig i just detta sammanhang.");
  expect(explanation).toBeVisible();
  expect(screen.getByText("Funktionell")).toBeVisible();
  expect(screen.getByText("Kategori i registret").nextElementSibling).toHaveTextContent("Funktionell");
  expect(screen.getByText("Observerades").nextElementSibling).toHaveTextContent("Efter att besökaren tackade nej");
  expect(screen.getByRole("link", { name: "Open Cookie Database" })).toHaveAttribute("href", cookie.assessment.catalogHint.sourceUrl);
  expect(screen.queryByText(cookie.assessment.reason)).not.toBeInTheDocument();
  expect(screen.getByText("/account")).not.toBeVisible();
  expect(screen.getByText("Förstapart")).not.toBeVisible();
  const technical = screen.getByText("Visa tekniska detaljer", { selector: "summary" });
  expect(explanation.compareDocumentPosition(technical) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  fireEvent.click(technical);
  expect(screen.getByText("/account")).toBeVisible();
  expect(screen.getByText("Förstapart")).toBeVisible();
  const metadata = within(technical.closest("details"));
  expect(metadata.getByText("Secure").nextElementSibling).toHaveTextContent("Ja");
  expect(metadata.getByText("HttpOnly").nextElementSibling).toHaveTextContent("Nej");
  expect(metadata.getByText("Sessionscookie")).toBeVisible();
});

test("translates the registry hint in older saved responses without a reason code", async () => {
  await changeReportLanguage("sv");
  render(<CookieDetails cookie={{ ...cookie, assessment: { ...cookie.assessment, reasonCode: undefined } }} />);
  fireEvent.click(screen.getByText("CookieConsent").closest("summary"));
  expect(screen.getByText(/Registret klassificerar cookien som funktionell/)).toBeVisible();
  expect(screen.queryByText(cookie.assessment.reason)).not.toBeInTheDocument();
});

test.each([
  ["Analytics", "Analys"], ["Marketing", "Marknadsföring"],
  ["Security", "Säkerhet"], ["Personalization", "Anpassning"],
])("translates registry category %s without claiming the cookie is necessary", async (category, label) => {
  await changeReportLanguage("sv");
  render(<CookieDetails cookie={{ ...cookie, assessment: {
    ...cookie.assessment, catalogHint: { ...cookie.assessment.catalogHint, category },
  } }} />);
  fireEvent.click(screen.getByText("CookieConsent").closest("summary"));
  expect(screen.getByText("Kategori i registret").nextElementSibling).toHaveTextContent(label);
  expect(screen.getByText(/Kontrollera hur cookien används/)).toBeVisible();
});

test("keeps an unknown legacy explanation under technical details instead of showing English in the Swedish overview", async () => {
  await changeReportLanguage("sv");
  const original = "A future service supplied an explanation.";
  render(<CookieDetails cookie={{ ...cookie, assessment: {
    purpose: "security", kind: "manualReview", reasonCode: "futureCode", reason: original,
  } }} />);
  fireEvent.click(screen.getByText("CookieConsent").closest("summary"));
  expect(screen.getByText(/Den ursprungliga motiveringen finns under tekniska detaljer/)).toBeVisible();
  expect(screen.getByText(original)).not.toBeVisible();
  fireEvent.click(screen.getByText("Visa tekniska detaljer", { selector: "summary" }));
  expect(screen.getByText(original)).toBeVisible();
  expect(screen.getByText(original)).toHaveAttribute("lang", "en");
});

test("uses the structured explanation code for WordPress consent cookies", async () => {
  await changeReportLanguage("sv");
  render(<CookieDetails cookie={{ ...cookie, name: "wp_consent_statistics", assessment: {
    purpose: "consentManagement", kind: "savesChoice", consentCategory: "statistics",
    reasonCode: "wordpressChoice", reason: "An older English explanation.",
    sourceUrl: "https://wordpress.org/plugins/wp-consent-api/",
  } }} />);
  fireEvent.click(screen.getByText("wp_consent_statistics").closest("summary"));
  expect(screen.getByText(/Namnet matchar en cookie från WordPress Consent API/)).toBeVisible();
  expect(screen.getByText("Troligt syfte").nextElementSibling).toHaveTextContent("Kommer ihåg besökarens val för kategorin Statistik");
  expect(screen.queryByText("An older English explanation.")).not.toBeInTheDocument();
  expect(screen.getByRole("link", { name: "Leverantörens dokumentation" })).toBeVisible();
});
