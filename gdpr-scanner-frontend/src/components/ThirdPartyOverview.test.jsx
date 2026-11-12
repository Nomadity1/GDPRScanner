import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import ThirdPartyOverview from "./ThirdPartyOverview";

const row = (id, domain, consentState, serviceName = null, serviceCategory = null) => ({
  id, domain, consentState, observationCount: 1, requestCount: 0, serviceName, serviceCategory,
});
const fixture = {
  thirdPartyDomainCount: 4, knownServiceCount: 2,
  observations: [
    { ...row("ga-before", "www.google-analytics.com", "BeforeConsent", "Google Analytics", "Analytics"), observationCount: 2, requestCount: 20 },
    row("ga-rejected", "www.google-analytics.com", "Rejected", "Google Analytics", "Analytics"),
    { ...row("ga-accepted", "www.google-analytics.com", "Accepted", "Google Analytics", "Analytics"), requestCount: 7 },
    row("youtube", "www.youtube.com", "Accepted", "YouTube", "Video"),
    row("youtube-nocookie", "www.youtube-nocookie.com", "Accepted", "YouTube", "Video"),
    row("unknown", "unknown-provider.example", "BeforeConsent"),
  ],
};

test("uses distinct totals and groups multiple domains under their known service", () => {
  render(<ThirdPartyOverview result={fixture} />);
  expect(screen.getByText("Third-party domains").nextElementSibling).toHaveTextContent("4");
  expect(screen.getByText("Identified services", { selector: "dt" }).nextElementSibling).toHaveTextContent("2");
  expect(screen.getAllByRole("heading", { name: "YouTube" })).toHaveLength(1);
  expect(screen.getByRole("heading", { name: "Google Analytics" })).toBeInTheDocument();
  expect(screen.getByText("Video")).toBeInTheDocument();
  expect(screen.getByText(/Only successfully collected measurements/)).toBeInTheDocument();
});

test("shows unknown domains separately without guessing a service", () => {
  render(<ThirdPartyOverview result={fixture} />);
  const unknown = screen.getByRole("heading", { name: "Domains without an identified service" }).parentElement;
  fireEvent.click(within(unknown).getByText(/View domains and measurements/));
  expect(within(unknown).getByText("unknown-provider.example")).toBeVisible();
  expect(within(unknown).queryByText("Google Analytics")).not.toBeInTheDocument();
  expect(within(unknown).getByText(/service could not be identified/)).toBeInTheDocument();
});

test("preserves each scenario and the stored observation and request counts", () => {
  render(<ThirdPartyOverview result={fixture} />);
  const service = screen.getByRole("heading", { name: "Google Analytics" }).closest("article");
  fireEvent.click(within(service).getByText(/View domains and measurements/));
  const table = within(service).getByRole("table", { name: "Google Analytics domains and measurements" });
  expect(within(table).getAllByText("www.google-analytics.com")).toHaveLength(3);
  expect(within(table).getByText("Before consent")).toBeVisible();
  expect(within(table).getByText("Rejected")).toBeVisible();
  expect(within(table).getByText("Accepted")).toBeVisible();
  const before = within(table).getByText("Before consent").closest("tr");
  expect(within(before).getByText("2")).toBeInTheDocument();
  expect(within(before).getByText("20")).toBeInTheDocument();
  const rejected = within(table).getByText("Rejected").closest("tr");
  expect(within(rejected).getByText("0")).toBeInTheDocument();
});

test("a saved empty result shows zero domains without implying compliance", () => {
  render(<ThirdPartyOverview result={{ thirdPartyDomainCount: 0, knownServiceCount: 0, observations: [] }} />);
  expect(screen.getByText("No third-party domains were observed in the collected measurements.")).toBeInTheDocument();
  expect(screen.getAllByText("0")).toHaveLength(2);
});

test("a missing summary is not displayed as zero observations", () => {
  render(<ThirdPartyOverview result={{ observations: null, thirdPartyDomainCount: null, knownServiceCount: null }} />);
  expect(screen.getByText("No third-party summary is available for this scan.")).toBeInTheDocument();
  expect(screen.queryByText("Third-party domains")).not.toBeInTheDocument();
  expect(screen.queryByText("0")).not.toBeInTheDocument();
});

test("an unknown-only result still displays the domain", () => {
  render(<ThirdPartyOverview result={{ thirdPartyDomainCount: 1, knownServiceCount: 0, observations: [row("one", "vendor.example", "Unknown")] }} />);
  expect(screen.getByText("No services were identified.")).toBeInTheDocument();
  fireEvent.click(screen.getByText(/View domains and measurements/));
  expect(screen.getByText("vendor.example")).toBeVisible();
  expect(screen.getByText("Consent state unknown")).toBeVisible();
});

test("known-only results do not invent unknown domains", () => {
  render(<ThirdPartyOverview result={{ thirdPartyDomainCount: 1, knownServiceCount: 1,
    observations: [row("one", "player.vimeo.com", "Accepted", "Vimeo", "Video")] }} />);
  expect(screen.getByText("All observed domains have an identified service.")).toBeInTheDocument();
  expect(screen.getByRole("heading", { name: "Vimeo" })).toBeInTheDocument();
});
