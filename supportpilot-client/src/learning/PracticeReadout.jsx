export function PracticeReadout({ label, card }) {
  return <article><h3>{label}</h3><p>{card.title} · {card.status}</p></article>;
}
