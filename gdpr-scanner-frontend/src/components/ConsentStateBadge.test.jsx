import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import ConsentStateBadge from "./ConsentStateBadge";

describe("ConsentStateBadge", () => {
  it("shows Before consent", () => {
    render(<ConsentStateBadge consentState="BeforeConsent" />);

    expect(screen.getByTestId("consent-state")).toHaveTextContent(
      "Before consent",
    );
  });

  it("shows Rejected", () => {
    render(<ConsentStateBadge consentState="Rejected" />);

    expect(screen.getByTestId("consent-state")).toHaveTextContent("Rejected");
  });

  it("shows Accepted", () => {
    render(<ConsentStateBadge consentState="Accepted" />);

    expect(screen.getByTestId("consent-state")).toHaveTextContent("Accepted");
  });

  it("falls back to Unknown", () => {
    render(<ConsentStateBadge consentState="Unknown" />);

    expect(screen.getByTestId("consent-state")).toHaveTextContent("Unknown");
  });
});
