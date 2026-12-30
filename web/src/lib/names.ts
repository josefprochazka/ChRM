/** Jméno, jak ho mají vidět ostatní: přezdívka, když si ji člověk nechal ukazovat, jinak jméno a příjmení. */
export const fullName = (p: { firstName: string; lastName?: string | null; shownAs?: string | null }) =>
  p.shownAs || (p.lastName ? `${p.firstName} ${p.lastName}` : p.firstName)
