import { act, fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../i18n";
import ExternalConnections from "./ExternalConnections";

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
  expect(services.getAllByRole("heading", { level: 5 })).toHaveLength(2);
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
