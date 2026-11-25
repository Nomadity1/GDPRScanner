import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../i18n";
import ExternalConnections from "./ExternalConnections";

test.each(["en", "sv"].flatMap(language => ["BeforeConsent", "Rejected", "both"].map(timing => [language, timing])))(
  "explains priority review from the assessed timing in %s (%s)", async (language, timing) => {
    await changeReportLanguage(language);
    const service = "Example Metrics";
    const domain = "metrics.example.com";
    const request = (id, kind) => ({ id, domain, partyType: "ThirdParty",
      requestUrl: "https://metrics.example.com/collect", resourceType: "fetch",
      assessment: { kind, path: "/collect" } });
    render(<ExternalConnections result={{
      observations: [{ domain, serviceName: service, consentState: "Accepted", requestCount: 1 }],
      policyReferences: [{ serviceName: service, status: "ServiceMentioned",
        excerpt: "Our policy mentions Example Metrics.", sourceUrl: "https://example.com/privacy" }],
    }} requestsByState={{
      BeforeConsent: [request("before", timing === "Rejected" ? "pageResource" : "analytics")],
      Rejected: [request("no", timing === "BeforeConsent" ? "consentManagement" : "advertising")],
      Accepted: [request("yes", "analytics")],
    }} />);
    const sv = language === "sv";
    fireEvent.click(screen.getByRole("button", { name: sv ? "Visa Granska först (1)" : "Show Review first (1)" }));
    const card = within(screen.getByRole("article"));
    expect(card.getByRole("heading", { name: service })).toBeVisible();
    expect(card.getByRole("heading", { name: sv ? "Varför bör detta granskas?" : "Why should this be reviewed?" })).toBeVisible();
    const measurement = sv ? {
      BeforeConsent: "innan besökaren gjorde ett val",
      Rejected: "efter att besökaren tackade nej",
      both: "både innan besökaren gjorde ett val och efter att besökaren tackade nej",
    }[timing] : {
      BeforeConsent: "before the visitor made a choice",
      Rejected: "after the visitor said no",
      both: "both before the visitor made a choice and after the visitor said no",
    }[timing];
    expect(card.getByText(sv
      ? `Skannern såg anrop till ${service} ${measurement}. Kontrollera vad anropen används till och om de kräver samtycke.`
      : `The scanner saw requests to ${service} ${measurement}. Check what the requests are used for and whether they require consent.`)).toBeVisible();
    expect(card.getByText(sv ? "Tjänsten nämns i integritetspolicyn" : "The service is mentioned in the privacy policy")).toBeVisible();
    expect(card.getByText(sv
      ? "Att tjänsten eller en mottagarkategori nämns i policyn visar inte i sig att tjänsten används korrekt eller att samtyckeskraven är uppfyllda."
      : "Mentioning the service or a recipient category in the policy does not in itself show that the service is used correctly or that consent requirements are met.")).toBeVisible();
    const excerpt = card.getByText("Our policy mentions Example Metrics.");
    expect(excerpt).not.toBeVisible();
    fireEvent.click(card.getByText(sv ? "Visa textutdrag" : "View excerpt"));
    expect(excerpt).toBeVisible();
    expect(card.getByRole("link", { name: sv ? "Öppna den granskade integritetspolicyn" : "Open the reviewed privacy policy" }))
      .toHaveAttribute("href", "https://example.com/privacy");
    expect(within(screen.getByRole("region", { name: sv ? "Granska först" : "Review first" })).queryByText(sv
      ? "Tjänster och domäner som skannern har markerat för prioriterad granskning."
      : "Services and domains the scanner has marked for priority review.")).not.toBeInTheDocument();
    expect(card.queryByText(sv ? "Granska först" : "Review first")).not.toBeInTheDocument();
    fireEvent.click(card.getByText(domain));
    expect(card.getByText("/collect", { selector: ".external-path-preview" })).toBeVisible();
  }
);

test("navigates between domain lists and distinct services without treating their counts as interchangeable", async () => {
  const observations = [
    { domain: "region1.google-analytics.com", serviceName: "Google Analytics", consentState: "Rejected", requestCount: 1 },
    { domain: "www.google-analytics.com", serviceName: "Google Analytics", consentState: "Accepted", requestCount: 1 },
    { domain: "consent.cookiebot.com", serviceName: "Cookiebot", consentState: "BeforeConsent", requestCount: 1 },
    { domain: "cdn.example.com", consentState: "BeforeConsent", requestCount: 1 },
  ];
  render(<ExternalConnections result={{ observations }} requestsByState={{
    BeforeConsent: [], Accepted: [],
    Rejected: [{ id: "ga", domain: observations[0].domain, partyType: "ThirdParty",
      assessment: { kind: "analytics" } }],
  }}><p>Network evidence remains available</p></ExternalConnections>);

  const navigation = within(screen.getByRole("group", { name: "Choose an external connections view" }));
  const review = navigation.getByRole("button", { name: "Show Review first (1)" });
  for (const button of navigation.getAllByRole("button")) {
    expect(button).toHaveAttribute("aria-pressed", "false");
    expect(button).toHaveAttribute("aria-expanded", "false");
  }
  expect(screen.queryByRole("region", { name: "Review first" })).not.toBeInTheDocument();
  expect(screen.queryByText("Google Analytics")).not.toBeInTheDocument();
  fireEvent.click(review);
  expect(review).toHaveAttribute("aria-pressed", "true");
  expect(review).toHaveAttribute("aria-expanded", "true");
  expect(screen.getByRole("region", { name: "Review first" })).toHaveTextContent("Google Analytics");
  expect(screen.queryByText("cdn.example.com")).not.toBeInTheDocument();

  fireEvent.click(navigation.getByRole("button", { name: "Show All external domains (4)" }));
  const all = within(screen.getByRole("region", { name: "All external domains" }));
  for (const { domain } of observations) expect(all.getByText(domain)).toBeVisible();

  fireEvent.click(navigation.getByRole("button", { name: "Show Identified services (2)" }));
  const services = within(screen.getByRole("region", { name: "Identified services" }));
  const serviceTable = within(services.getByRole("table", { name: "Identified services" }));
  expect(serviceTable.getAllByRole("rowheader")).toHaveLength(2);
  expect(services.queryByText("region1.google-analytics.com")).not.toBeInTheDocument();
  fireEvent.click(serviceTable.getByRole("button", { name: "Google Analytics" }));
  expect(services.getByRole("region", { name: "Google Analytics" })).toHaveTextContent("region1.google-analytics.com");
  expect(services.getByRole("region", { name: "Google Analytics" })).toHaveTextContent("www.google-analytics.com");
  expect(services.queryByText("cdn.example.com")).not.toBeInTheDocument();

  fireEvent.click(navigation.getByRole("button", { name: "Show Other external domains (2)" }));
  const other = within(screen.getByRole("region", { name: "Other external domains" }));
  expect(other.getByText("cdn.example.com")).toBeVisible();
  expect(other.getByText("consent.cookiebot.com")).toBeVisible();
  expect(other.queryByText("region1.google-analytics.com")).not.toBeInTheDocument();
  expect(other.queryByText("www.google-analytics.com")).not.toBeInTheDocument();

  await act(() => changeReportLanguage("sv"));
  expect(screen.getByRole("button", { name: "Visa Övriga externa domäner (2)" })).toHaveAttribute("aria-pressed", "true");
  expect(screen.getByRole("region", { name: "Övriga externa domäner" })).toHaveTextContent("cdn.example.com");
  fireEvent.click(screen.getByRole("button", { name: "Visa Granska först (1)" }));
  expect(screen.getByRole("region", { name: "Granska först" })).toHaveTextContent("Google Analytics");
  fireEvent.click(screen.getByRole("button", { name: "Visa Granska först (1)" }));
  expect(screen.queryByRole("region", { name: "Granska först" })).not.toBeInTheDocument();
  expect(screen.getByRole("button", { name: "Visa Granska först (1)" })).toHaveAttribute("aria-pressed", "false");
  expect(screen.getByRole("button", { name: "Visa Granska först (1)" })).toHaveAttribute("aria-expanded", "false");
  expect(screen.getByText("Network evidence remains available")).toBeVisible();
});

test("excludes a priority domain without an identified vendor from the remaining domains", () => {
  render(<ExternalConnections requestsByState={{ BeforeConsent: [
    { id: "unknown-analytics", domain: "analytics.example.com", partyType: "ThirdParty", assessment: { kind: "analytics" } },
    { id: "static", domain: "static.example.com", partyType: "ThirdParty" },
  ] }} />);
  expect(screen.getByRole("button", { name: "Show Identified services (0)" })).toBeVisible();
  fireEvent.click(screen.getByRole("button", { name: "Show Review first (1)" }));
  expect(screen.getByRole("region", { name: "Review first" })).toHaveTextContent("analytics.example.com");
  fireEvent.click(screen.getByRole("button", { name: "Show Other external domains (1)" }));
  const other = within(screen.getByRole("region", { name: "Other external domains" }));
  expect(other.getByText("static.example.com")).toBeVisible();
  expect(other.queryByText("analytics.example.com")).not.toBeInTheDocument();
});

test("distinguishes measured empty lists from unavailable external connection data", () => {
  const { rerender } = render(<ExternalConnections requestsByState={{ BeforeConsent: [] }} />);
  for (const [label, message] of [
    ["Identified services", "No external services could be identified."],
    ["Review first", "No services or domains were marked for priority review."],
    ["Other external domains", "No other external domains were observed."],
  ]) {
    fireEvent.click(screen.getByRole("button", { name: `Show ${label} (0)` }));
    expect(screen.getByText(message)).toBeVisible();
  }
  rerender(<ExternalConnections />);
  expect(screen.getByText("External connections could not be checked.")).toBeVisible();
  expect(screen.queryByRole("group", { name: "Choose an external connections view" })).not.toBeInTheDocument();
});

test("summarizes services across measurements and distinguishes missing comparisons from unavailable policy data", async () => {
  render(<ExternalConnections result={{
    observations: [
      { domain: "region1.google-analytics.com", serviceName: "Google Analytics", serviceCategory: "Analytics", consentState: "Rejected", requestCount: 20 },
      { domain: "region1.google-analytics.com", serviceName: "Google Analytics", serviceCategory: "Analytics", consentState: "Accepted", requestCount: 3 },
      { domain: "video.example.com", serviceName: "VideoHost", serviceCategory: "Video", consentState: "Accepted", requestCount: 1 },
    ],
    policyReferences: [
      { serviceName: "Google Analytics", status: "ServiceMentioned", excerpt: "We use Google Analytics for site statistics.", sourceUrl: "https://example.com/privacy" },
      { serviceName: "VideoHost", status: "Unavailable" },
    ],
  }} requestsByState={{
    BeforeConsent: [{ id: "banner", domain: "consent.cookiebot.com", partyType: "ThirdParty", occurrenceCount: 6,
      assessment: { kind: "consentManagement", reasonCode: "cookiebotScript" } }],
    Rejected: [{ id: "ga", domain: "region1.google-analytics.com", partyType: "ThirdParty", occurrenceCount: 2,
      assessment: { kind: "analytics" } }],
    Accepted: [],
  }} />);
  fireEvent.click(screen.getByRole("button", { name: "Show Identified services (3)" }));
  const table = within(screen.getByRole("table", { name: "Identified services" }));
  expect(table.getAllByRole("columnheader").map(header => header.textContent)).toEqual(["Service", "Likely purpose", "Policy check", "Requests"]);
  const cookieRow = within(table.getByRole("button", { name: "Cookiebot" }).closest("tr"));
  expect(cookieRow.getByText("Not compared")).toBeVisible();
  expect(cookieRow.getAllByRole("cell").at(-1)).toHaveTextContent(/^6$/);
  const analyticsRow = within(table.getByRole("button", { name: "Google Analytics" }).closest("tr"));
  expect(analyticsRow.getByText("Service mentioned")).toBeVisible();
  expect(analyticsRow.getByText("Review first")).toBeVisible();
  expect(analyticsRow.getAllByRole("cell").at(-1)).toHaveTextContent(/^5$/);
  expect(table.getByText("Policy data unavailable")).toBeVisible();
  expect(screen.queryByText("region1.google-analytics.com")).not.toBeInTheDocument();
  expect(screen.queryByText("We use Google Analytics for site statistics.")).not.toBeInTheDocument();

  const analyticsToggle = table.getByRole("button", { name: "Google Analytics" });
  fireEvent.click(analyticsToggle);
  const analytics = within(screen.getByRole("region", { name: "Google Analytics" }));
  expect(analytics.getAllByText("After No")[0]).toBeVisible();
  expect(analytics.getAllByText("After Yes")[0]).toBeVisible();
  expect(analytics.getByText("region1.google-analytics.com")).toBeVisible();
  expect(analytics.getByText("We use Google Analytics for site statistics.")).not.toBeVisible();
  fireEvent.click(analytics.getByText("View excerpt"));
  expect(analytics.getByText("We use Google Analytics for site statistics.")).toBeVisible();

  await act(() => changeReportLanguage("sv"));
  expect(screen.getByRole("table", { name: "Identifierade tjänster" })).toBeVisible();
  expect(table.getByRole("columnheader", { name: "Troligt syfte" })).toBeVisible();
  expect(analytics.getByText("Tjänsten nämns i integritetspolicyn")).toBeVisible();
  fireEvent.click(table.getByRole("button", { name: "Cookiebot" }));
  expect(screen.queryByRole("region", { name: "Google Analytics" })).not.toBeInTheDocument();
  const cookie = within(screen.getByRole("region", { name: "Cookiebot" }));
  expect(cookie.getByText("Ingen sparad policyjämförelse finns för den här tjänsten.")).toBeVisible();
  expect(cookie.queryByText("Integritetspolicyn kunde inte kontrolleras")).not.toBeInTheDocument();
  fireEvent.click(table.getByRole("button", { name: "Cookiebot" }));
  expect(screen.queryByRole("region", { name: "Cookiebot" })).not.toBeInTheDocument();
});
