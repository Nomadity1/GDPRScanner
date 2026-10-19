import { fireEvent, render, screen, within } from "@testing-library/react";
import { expect, test } from "vitest";
import NetworkObservations from "./NetworkObservations";

test("counts all requests, counts domains once, and retains the full expandable list", () => {
  render(<NetworkObservations observations={[
    { id: "1", domain: "example.com", resourceType: "document", consentState: "BeforeConsent" },
    { id: "2", domain: "EXAMPLE.com", resourceType: "script", consentState: "BeforeConsent" },
    { id: "3", domain: "cdn.example.com", resourceType: "image", consentState: "BeforeConsent" },
  ]} />);

  expect(screen.getByRole("heading", { name: "Network requests — Before consent" })).toBeInTheDocument();
  expect(screen.getByText("Requests").nextElementSibling).toHaveTextContent(/^3$/);
  expect(screen.getByText("Unique domains").nextElementSibling).toHaveTextContent(/^2$/);

  const summary = screen.getByText("View all network requests (3)");
  const details = summary.closest("details");
  expect(details).not.toHaveAttribute("open");
  expect(screen.getByText("cdn.example.com")).not.toBeVisible();

  fireEvent.click(summary);
  expect(details).toHaveAttribute("open");
  expect(within(details).getAllByRole("listitem")).toHaveLength(3);
  expect(screen.getByText("cdn.example.com")).toBeVisible();
  expect(screen.getByText("document")).toBeVisible();
  expect(screen.getByText("script")).toBeVisible();
  expect(screen.getByText("image")).toBeVisible();
  expect(within(details).getAllByText("Before consent")).toHaveLength(3);
});

test("shows zero counts and an empty message without an expandable empty list", () => {
  const { container } = render(<NetworkObservations observations={[]} />);
  expect(screen.getByText("Requests").nextElementSibling).toHaveTextContent(/^0$/);
  expect(screen.getByText("Unique domains").nextElementSibling).toHaveTextContent(/^0$/);
  expect(screen.getByText("No network requests were observed.")).toBeInTheDocument();
  expect(container.querySelector("details")).toBeNull();
});
