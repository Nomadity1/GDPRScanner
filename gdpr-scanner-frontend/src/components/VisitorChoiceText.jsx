import { useTranslation } from "react-i18next";
import "./VisitorChoiceText.css";

export default function VisitorChoiceText({ text, state, states = [state] }) {
  const { t } = useTranslation();
  const words = states.filter(value => value === "Accepted" || value === "Rejected")
    .map(value => t(`choice.word.${value}`));
  if (words.length === 0) return text;
  const parts = text.split(new RegExp(`\\b(${words.join("|")})\\b`, "gi"));
  return parts.map((part, index) => index % 2 === 1
    ? <strong key={index} className="visitor-choice-word">{part}</strong>
    : part);
}
