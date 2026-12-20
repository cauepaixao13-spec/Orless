# Revisão de segurança

> Este documento descreve o que foi **revisado, corrigido e o que ainda depende de validação externa**. **O sistema não é declarado
> seguro nem pronto para produção**: faltam testes de intrusão, revisão independente e itens listados em "Pendente".

## Resultado da revisão

| Área | Situação | Detalhe |
|---|---|---|
| Senhas | Adequado | BCrypt; política mínima de 8 caracteres; troca de senha exige a atual |
| Login | **Corrigido** | Bloqueio temporário após 5 falhas em 15 min (por e-mail, via hash); mensagem genérica; verificação "fantasma" contra enumeração por tempo de resposta |
| JWT | Adequado, com limites | Valida emissor, público, expiração e assinatura; 60 min. **Pendente:** refresh/revogação de tokens e troca de senha não encerra sessões abertas |
| MFA | **Pendente** | Não implementado |
| Token no navegador | Risco aceito e documentado | `sessionStorage`. O frontend não usa `innerHTML`, `bypassSecurityTrust` nem `eval` (verificado por busca no código). CSP em modo *report-only* |
| CSRF | Não aplicável | Autenticação por cabeçalho `Authorization` (sem cookies de sessão) |
| XSS | Mitigado | Angular escapa por padrão; ver CSP |
| CORS | Adequado | Lista explícita de origens (`Cors__Origins__N`) |
| Rate limiting | **Corrigido** | `auth` 10/min, `heavy` 20/min, global 300/min por IP. **Correção:** o IP real agora é lido de `X-Forwarded-For` (antes seria o do proxy, compartilhado por todos). Limites em memória: valem por instância |
| Validação de entrada | Adequado | DataAnnotations e validação de enums; EF Core parametriza consultas (sem SQL concatenado) |
| Upload | **Reforçado** | 5 MB, só `.csv`/`.ofx`, 5.000 linhas, processamento em memória, nome do arquivo nunca usado como caminho, arquivo descartado |
| Isolamento entre usuários | Revisado | Toda consulta filtra pelo usuário do token; recurso alheio responde 404. **Pendente:** testes de integração automatizados dessa propriedade |
| Segredos e configuração | Adequado | Variáveis de ambiente; `.env.example` sem valores; `Jwt__Key` mínimo de 32 caracteres, sem ela a API não inicia |
| Logs | **Corrigido** | Sem dados financeiros; EF em `Warning`; trilha de auditoria pseudonimizada |
| Cabeçalhos | **Novo** | API: `nosniff`, `X-Frame-Options`, `Referrer-Policy`, CSP restritiva, `Cache-Control: no-store`, HSTS fora de desenvolvimento. Frontend (Vercel): mesmos, mais CSP em *report-only* |
| Swagger | Configurável | Ligado para avaliação; desligue com `Swagger__Enabled=false` em produção real |
| Banco (Supabase) | Parcial | RLS habilitado nas tabelas existentes; **tabelas criadas por novas migrations precisam de RLS habilitado manualmente**; plano gratuito sem backup |
| Dependências | Parcial | Aviso NU1903 (Microsoft.Bcl.Cryptography 10.0.2) tratado com referência explícita à versão `10.0.*`; **confirmar no próximo restore** |

## Pendente (depende de terceiros ou de mais trabalho)

- Teste de intrusão e revisão independente; SAST/DAST no CI; varredura periódica de dependências.
- MFA, recuperação de senha, verificação de e-mail, revogação de sessões.
- Backup e recuperação de desastres testados; monitoramento e alertas operacionais; plano de resposta a incidentes (comunicação à ANPD, conforme a Resolução CD/ANPD nº 15/2024).
- Promover a CSP de *report-only* para *enforce* após testar no navegador.
- Testes de carga, e rate limit distribuído se houver mais de uma instância.
- Rotação de qualquer credencial que já tenha sido exposta em canais não seguros (por exemplo, colada em chat ou log).
- Validação jurídica/regulatória (ver `docs/PRIVACIDADE.md` e `docs/OPEN_FINANCE.md`).
