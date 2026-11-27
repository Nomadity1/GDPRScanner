import { act, render, screen } from "@testing-library/react";
import { expect, test } from "vitest";
import { changeReportLanguage } from "../../i18n";
import FormObservations from "./FormObservations";

test.each([
  ["sv", "Inga formulär hittades i sökningen på svenska inom testets gränser. Därför visas formulär från sidor på engelska."],
  ["en", "No forms were found in the Swedish search within the test limits. Forms from English pages are shown instead."],
])("explains a language fallback in %s without translating source text", async (language, explanation) => {
  await act(() => changeReportLanguage(language));
  render(<FormObservations observations={[{
    formId: "english", pageLanguage: "en", languageFallbackFrom: "sv",
    identification: { name: "Get our GDPR Guide!", nameSource: "FormHeading" }, fieldObservations: [],
  }]} />);
  expect(screen.getByRole("note")).toHaveTextContent(explanation);
  expect(screen.getByRole("button", { name: /Get our GDPR Guide!/ })).toBeVisible();
});

test("does not invent a fallback explanation for a preferred or legacy result", () => {
  const { rerender } = render(<FormObservations observations={[{ formId: "sv", pageLanguage: "sv", fieldObservations: [] }]} />);
  expect(screen.queryByRole("note")).not.toBeInTheDocument();
  rerender(<FormObservations observations={[{ formId: "legacy", fieldObservations: [] }]} />);
  expect(screen.queryByRole("note")).not.toBeInTheDocument();
});
