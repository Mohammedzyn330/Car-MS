import { Fragment, type CSSProperties } from 'react'

/** The words rise into place one after another. Whole words, because Arabic letters are joined. */
export function KineticText({ text }: { text: string }) {
  return text.split(' ').map((word, index) => (
    <Fragment key={index}>
      {/* Outside the moving words, or a screen reader reads them as one. */}
      {index > 0 && ' '}
      <span className="kinetic-word" style={{ '--i': index } as CSSProperties}>
        {word}
      </span>
    </Fragment>
  ))
}
