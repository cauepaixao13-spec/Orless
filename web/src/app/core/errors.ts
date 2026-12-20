import { HttpErrorResponse } from '@angular/common/http';

export function isOffline(err: unknown): boolean {
  return err instanceof HttpErrorResponse && err.status === 0;
}

/** Converte erros da API (ProblemDetails / validação) em uma mensagem curta em português. */
export function errorMessage(err: unknown): string {
  if (!(err instanceof HttpErrorResponse)) return 'Ocorreu um erro inesperado.';
  if (err.status === 0) return 'Não foi possível conectar ao servidor. Verifique sua conexão com a internet.';
  if (err.status === 429) return err.error?.title ?? 'Muitas tentativas. Aguarde um pouco e tente novamente.';
  if (err.status === 401) return err.error?.title ?? 'Sessão expirada ou credenciais inválidas.';
  const body = err.error;
  if (body?.errors && typeof body.errors === 'object') {
    const first = Object.values(body.errors as Record<string, string[]>)[0];
    if (Array.isArray(first) && first.length) return first[0];
  }
  if (typeof body?.title === 'string') return body.title;
  return `Erro ${err.status}: não foi possível concluir a operação.`;
}
