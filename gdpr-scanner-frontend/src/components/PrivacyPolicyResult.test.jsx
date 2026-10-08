import { render, screen } from "@testing-library/react";
import { expect, test } from "vitest";
import PrivacyPolicyResult from "./PrivacyPolicyResult";

// Verify that each detection outcome is explained to the user.
test.each([
  ["Found", "A privacy-policy link was found."],
  ["NotDetected", "No privacy-policy link was detected on the scanned page."],
  ["CouldNotCheck", "The page could not be checked for a privacy-policy link."],
])("displays the %s detection outcome", (detectionStatus, message) => {
  render(<PrivacyPolicyResult policy={{ detectionStatus }} />);

  expect(screen.getByText(message)).toBeInTheDocument();
});

// An unavailable result must not be presented as a completed search.
test("shows that the result is unavailable when policy is null", () => {
  render(<PrivacyPolicyResult policy={null} />);

  expect(
    screen.getByText("Privacy-policy result is not available yet."),
  ).toBeInTheDocument();

  expect(
    screen.queryByText(
      "No privacy-policy link was detected on the scanned page.",
    ),
  ).not.toBeInTheDocument();
});

test("displays the detected policy URL as a link", () => {
  render(
    <PrivacyPolicyResult
      policy={{
        detectionStatus: "Found",
        policyUrl: "https://example.com/privacy",
      }}
    />,
  );

  const link = screen.getByRole("link", {
    name: "Open privacy policy",
  });

  expect(link).toHaveAttribute("href", "https://example.com/privacy");
  expect(link).toHaveAttribute("target", "_blank");
  expect(link).toHaveAttribute("rel", "noopener noreferrer");
});

test.each([null, "", "javascript:alert(1)", "ftp://example.com/privacy"])(
  "does not render a link for an unsupported URL: %s",
  (policyUrl) => {
    render(
      <PrivacyPolicyResult
        policy={{
          detectionStatus: "Found",
          policyUrl,
        }}
      />,
    );

    expect(screen.queryByRole("link")).not.toBeInTheDocument();
  },
);

test("shows the retrieval error and keeps the policy link visible", () => {
  render(
    <PrivacyPolicyResult
      policy={{
        detectionStatus: "Found",
        retrievalStatus: "Failed",
        policyUrl: "https://example.com/privacy",
        errorMessage: "The privacy-policy page took too long to load.",
      }}
    />,
  );

  // Explain the failure without hiding the detected policy link.
  expect(screen.getByRole("alert")).toHaveTextContent(
    "The privacy-policy page took too long to load.",
  );

  expect(
    screen.getByRole("link", { name: "Open privacy policy" }),
  ).toHaveAttribute("href", "https://example.com/privacy");
});

test.each([null, "", "   "])(
  "shows a fallback when the retrieval error is empty: %s",
  (errorMessage) => {
    render(
      <PrivacyPolicyResult
        policy={{
          detectionStatus: "Found",
          retrievalStatus: "Failed",
          policyUrl: "https://example.com/privacy",
          errorMessage,
        }}
      />,
    );

    expect(screen.getByRole("alert")).toHaveTextContent(
      "The privacy-policy link was found, but its content could not be retrieved.",
    );
  },
);

test("explains that detecting a policy does not confirm legal sufficiency", () => {
  render(
    <PrivacyPolicyResult
      policy={{
        detectionStatus: "Found",
        retrievalStatus: "Succeeded",
        policyUrl: "https://example.com/privacy",
      }}
    />,
  );

  expect(
    screen.getByText(
      /Finding a privacy policy does not confirm that its content is legally sufficient/,
    ),
  ).toBeInTheDocument();
});
