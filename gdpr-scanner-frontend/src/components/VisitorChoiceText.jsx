import { useTranslation } from "react-i18next";
import "./VisitorChoiceText.css";

export default function VisitorChoiceText({ text, state }) {
  const { t } = useTranslation();
  if (state !== "Accepted" && state !== "Rejected") return text;
  const word = t(`choice.word.${state}`);
  const match = new RegExp(`\\b${word}\\b`, "i").exec(text);
  if (!match) return text;
  return (
    <>
      {text.slice(0, match.index)}
      <strong className="visitor-choice-word">{match[0]}</strong>
      {text.slice(match.index + match[0].length)}
    </>
  );
}
