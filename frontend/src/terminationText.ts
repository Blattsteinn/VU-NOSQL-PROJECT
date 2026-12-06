import type { Termination } from './api'

export const terminationText: Record<Termination, string> = {
  checkmate: 'checkmate',
  stalemate: 'stalemate',
  repetition: 'threefold repetition',
  insufficientMaterial: 'insufficient material',
  timeout: 'timeout',
  resignation: 'resignation',
  agreement: 'agreement',
  abandoned: 'abandonment',
}
