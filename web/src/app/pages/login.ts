import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { errorMessage } from '../core/errors';
import { Logo } from '../shared/logo';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, Logo],
  template: `
    <main class="auth-wrap">
      <section class="card auth-card">
        <div class="login-logo"><app-logo [size]="56" /></div>
        <p class="tagline">Sua segurança financeira, sempre com você.</p>
        <p class="muted">Veja o que há de estranho no seu extrato e saiba o que fazer.</p>

        <div class="tabs" role="tablist">
          <button type="button" role="tab" [class.active]="mode() === 'login'" [attr.aria-selected]="mode() === 'login'" (click)="setMode('login')">Entrar</button>
          <button type="button" role="tab" [class.active]="mode() === 'register'" [attr.aria-selected]="mode() === 'register'" (click)="setMode('register')">Criar conta</button>
        </div>

        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          @if (mode() === 'register') {
            <label for="name">Nome</label>
            <input id="name" type="text" formControlName="name" autocomplete="name" />
          }
          <label for="email">E-mail</label>
          <input id="email" type="email" formControlName="email" autocomplete="email" />

          <label for="password">Senha</label>
          <input id="password" type="password" formControlName="password"
                 [attr.autocomplete]="mode() === 'login' ? 'current-password' : 'new-password'" />
          @if (mode() === 'register') { <small class="muted">Mínimo de 8 caracteres.</small> }

          @if (error()) { <p class="alert-box error" role="alert">{{ error() }}</p> }

          <button type="submit" class="btn primary block" [disabled]="busy()">
            {{ busy() ? 'Aguarde…' : mode() === 'login' ? 'Entrar' : 'Criar conta' }}
          </button>
        </form>
        <p class="muted small">Não pedimos senha do banco, CVV nem número completo do cartão.</p>
      </section>
    </main>
  `,
})
export class LoginPage {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly mode = signal<'login' | 'register'>('login');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
  });

  protected setMode(mode: 'login' | 'register'): void {
    this.mode.set(mode);
    this.error.set(null);
    const name = this.form.controls.name;
    name.setValidators(mode === 'register' ? [Validators.required, Validators.minLength(2)] : []);
    name.updateValueAndValidity();
  }

  protected submit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      this.error.set('Confira os campos: e-mail válido e senha com pelo menos 8 caracteres.');
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const { name, email, password } = this.form.getRawValue();
    const request$ = this.mode() === 'login'
      ? this.auth.login(email, password)
      : this.auth.register(name, email, password);

    request$.subscribe({
      next: () => { this.busy.set(false); void this.router.navigate(['/dashboard']); },
      error: (err: unknown) => { this.busy.set(false); this.error.set(errorMessage(err)); },
    });
  }
}
