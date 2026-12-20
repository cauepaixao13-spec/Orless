import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { errorMessage } from '../core/errors';
import { Icon } from '../shared/icon';
import { Logo } from '../shared/logo';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, Icon, Logo],
  template: `
    <div class="auth">
      <section class="auth-brand">
        <app-logo [size]="40" />
        <div class="auth-pitch">
          <h1>Entenda o que acontece com o seu dinheiro, com explicações claras.</h1>
          <p>O ORLESS observa suas movimentações, aponta o que foge do seu padrão e diz o que fazer, sem guardar o seu extrato.</p>
          <ul class="pitch-list">
            <li><span class="pitch-icon"><app-icon name="activity" [size]="18" /></span><div><strong>Alertas explicáveis</strong><span>Cada alerta mostra os fatores e como a pontuação foi calculada.</span></div></li>
            <li><span class="pitch-icon"><app-icon name="lock" [size]="18" /></span><div><strong>Privacidade por design</strong><span>Não guardamos extratos. Arquivos são descartados após a análise.</span></div></li>
            <li><span class="pitch-icon"><app-icon name="link" [size]="18" /></span><div><strong>Você no controle</strong><span>Consentimentos revogáveis a qualquer momento, e exclusão de dados.</span></div></li>
          </ul>
        </div>
        <p class="auth-foot">Projeto acadêmico em evolução. Alertas são indícios, não confirmação de fraude.</p>
      </section>

      <section class="auth-form">
        <div class="auth-card">
          <h2>{{ mode() === 'login' ? 'Entrar no ORLESS' : 'Criar sua conta' }}</h2>
          <p class="muted">{{ mode() === 'login' ? 'Acesse seu painel de monitoramento.' : 'Leva menos de um minuto. Não pedimos dados bancários.' }}</p>

          <div class="tabs" role="tablist">
            <button type="button" role="tab" class="tab" [class.active]="mode() === 'login'" [attr.aria-selected]="mode() === 'login'" (click)="setMode('login')">Entrar</button>
            <button type="button" role="tab" class="tab" [class.active]="mode() === 'register'" [attr.aria-selected]="mode() === 'register'" (click)="setMode('register')">Criar conta</button>
          </div>

          <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
            @if (mode() === 'register') {
              <div class="field">
                <label for="name">Nome</label>
                <input id="name" class="input" type="text" formControlName="name" autocomplete="name" [class.invalid]="invalid('name')" />
                @if (invalid('name')) { <span class="error-text">Informe seu nome (mínimo 2 letras).</span> }
              </div>
            }
            <div class="field">
              <label for="email">E-mail</label>
              <input id="email" class="input" type="email" formControlName="email" autocomplete="email" [class.invalid]="invalid('email')" />
              @if (invalid('email')) { <span class="error-text">Informe um e-mail válido.</span> }
            </div>
            <div class="field">
              <label for="password">Senha</label>
              <div class="input-group">
                <input id="password" class="input" [type]="show() ? 'text' : 'password'" formControlName="password"
                       [attr.autocomplete]="mode() === 'login' ? 'current-password' : 'new-password'" [class.invalid]="invalid('password')" />
                <button type="button" class="input-addon" [attr.aria-label]="show() ? 'Ocultar senha' : 'Mostrar senha'" (click)="show.set(!show())">
                  <app-icon name="eye" [size]="18" />
                </button>
              </div>
              @if (invalid('password')) { <span class="error-text">A senha deve ter pelo menos 8 caracteres.</span> }
              @else if (mode() === 'register') { <span class="hint">Mínimo de 8 caracteres.</span> }
            </div>

            @if (error()) { <div class="banner banner-danger" role="alert"><app-icon name="warning" [size]="18" /><span>{{ error() }}</span></div> }

            <button type="submit" class="btn btn-primary btn-block" [disabled]="busy()">
              @if (busy()) { <span class="spinner spinner-sm" aria-hidden="true"></span> Aguarde… }
              @else { {{ mode() === 'login' ? 'Entrar' : 'Criar conta' }} }
            </button>
          </form>
          <p class="hint center">Nunca pedimos senha do banco, CVV nem número completo do cartão.</p>
        </div>
      </section>
    </div>
  `,
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly mode = signal<'login' | 'register'>('login');
  protected readonly busy = signal(false);
  protected readonly show = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
  });

  protected invalid(name: 'name' | 'email' | 'password'): boolean {
    const c = this.form.controls[name];
    return c.invalid && (c.touched || c.dirty);
  }

  protected setMode(mode: 'login' | 'register'): void {
    this.mode.set(mode);
    this.error.set(null);
    const name = this.form.controls.name;
    name.setValidators(mode === 'register' ? [Validators.required, Validators.minLength(2)] : []);
    name.updateValueAndValidity();
  }

  protected submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) return;

    this.busy.set(true);
    this.error.set(null);
    const { name, email, password } = this.form.getRawValue();
    const request$ = this.mode() === 'login' ? this.auth.login(email, password) : this.auth.register(name, email, password);

    request$.subscribe({
      next: () => { this.busy.set(false); void this.router.navigate(['/dashboard']); },
      error: (err: unknown) => { this.busy.set(false); this.error.set(errorMessage(err)); },
    });
  }
}
