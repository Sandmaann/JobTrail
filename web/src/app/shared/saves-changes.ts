/** A form section that a surrounding page can ask to save what was entered. */
export interface SavesChanges {
  /** Saves unsaved changes. False when they are invalid or saving failed; the section then shows why. */
  saveChanges(): Promise<boolean>;
}
