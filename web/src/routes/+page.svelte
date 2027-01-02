<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { changeEmail, forgotPassword, getSession, logIn, logOut, register, resend, type Session } from '#lib/api.ts';
	import AccountPage from '#lib/components/AccountPage.svelte';
	import PasswordField from '#lib/components/PasswordField.svelte';
	import { t } from '#lib/i18n/index.ts';

	type Mode = 'register' | 'login' | 'forgot' | 'needsEmail';

	let session = $state<Session | null>(null);
	let mode = $state<Mode>('login');
	let email = $state('');
	let name = $state('');
	let password = $state('');
	let rememberMe = $state(false);
	let problem = $state('');
	let busy = $state(false);

	/** Shown instead of the form once a mail is on its way; `id` when it can be sent again. */
	let sent = $state<{ text: string; id?: string } | null>(null);
	let sentAgain = $state(false);

	onMount(async () => {
		session = await getSession().catch(() => ({ authenticated: false }));
	});

	function show(next: Mode) {
		mode = next;
		problem = '';
		sent = null;
		sentAgain = false;
	}

	async function submit(event: SubmitEvent) {
		event.preventDefault();
		busy = true;
		problem = '';
		const address = email.trim();
		if (mode === 'login') {
			const answer = await logIn(address, password, rememberMe);
			problem = answer.problem ?? '';
			if (answer.data?.needsEmail) {
				name = answer.data.name;
				email = '';
				mode = 'needsEmail';
			} else if (answer.data) await goto(resolve('/play'));
		} else if (mode === 'register') {
			const answer = await register(address, name.trim(), password);
			problem = answer.problem ?? '';
			if (answer.data) sent = { text: t.account.sentRegister(address), id: answer.data.id };
		} else if (mode === 'forgot') {
			const answer = await forgotPassword(address);
			problem = answer.problem ?? '';
			if (answer.data) sent = { text: t.account.sentForgot(address) };
		} else {
			const answer = await changeEmail(address, password, name);
			problem = answer.problem ?? '';
			if (answer.data) sent = { text: t.account.sentAddress(address) };
		}
		busy = false;
	}

	async function sendAgain() {
		if (!sent?.id) return;
		busy = true;
		const answer = await resend(sent.id);
		problem = answer.problem ?? '';
		sentAgain = !problem;
		busy = false;
	}

	async function signOut() {
		await logOut();
		session = { authenticated: false };
	}
</script>

<AccountPage>
	{#if session?.authenticated}
		<div class="actions">
			<button class="primary" onclick={() => goto(resolve('/play'))}>{t.playAs(session.name ?? '')}</button>
			<button onclick={() => goto(resolve('/account'))}>{t.account.open}</button>
			<button onclick={signOut}>{t.signOut}</button>
		</div>
	{:else if sent}
		<div role="status">
			<h2>{t.account.sentTitle}</h2>
			<p>{sent.text}</p>
			<p>{t.account.spam}</p>
			{#if sentAgain}<p>{t.account.sentAgain}</p>{/if}
		</div>
		{#if problem}<p class="problem" role="alert">{problem}</p>{/if}
		<div class="actions">
			{#if sent.id}
				<button disabled={busy} onclick={sendAgain}>{t.account.sendAgain}</button>
			{/if}
			<button onclick={() => show('login')}>{t.account.back}</button>
		</div>
	{:else if session}
		{#if mode === 'login' || mode === 'register'}
			<div class="tabs">
				<button aria-pressed={mode === 'login'} onclick={() => show('login')}>{t.logIn}</button>
				<button aria-pressed={mode === 'register'} onclick={() => show('register')}>{t.createAccount}</button>
			</div>
		{:else if mode === 'forgot'}
			<h2>{t.account.forgotTitle}</h2>
			<p>{t.account.forgotBody}</p>
		{:else}
			<h2>{t.account.needsTitle}</h2>
			<p>{t.account.needsBody(name)}</p>
		{/if}

		<form onsubmit={submit}>
			<div class="field">
				<label for="email">{t.account.email}</label>
				<!-- Not type="email" when logging in: an older player logs in with the name -->
				<input
					id="email"
					type={mode === 'login' ? 'text' : 'email'}
					inputmode="email"
					bind:value={email}
					required
					maxlength="254"
					autocomplete={mode === 'login' ? 'username' : 'email'}
					autocapitalize="off"
					spellcheck="false"
				/>
			</div>

			{#if mode === 'register'}
				<div class="field">
					<label for="name">{t.playerName}</label>
					<input id="name" type="text" bind:value={name} required maxlength="20" autocomplete="nickname" autocapitalize="off" spellcheck="false" aria-describedby="name-hint" />
					<small id="name-hint">{t.nameHint}</small>
				</div>
			{/if}

			{#if mode === 'register' || mode === 'login'}
				<PasswordField bind:value={password} fresh={mode === 'register'} />
			{/if}
			{#if mode === 'login'}
				<div class="row">
					<label class="tick"><input type="checkbox" bind:checked={rememberMe} /> {t.rememberMe}</label>
					<button type="button" class="link" onclick={() => show('forgot')}>{t.account.forgot}</button>
				</div>
			{/if}

			{#if problem}
				<p class="problem" role="alert">{problem}</p>
				{#if mode === 'login'}<small>{t.account.loginHint}</small>{/if}
			{/if}

			<button class="primary" disabled={busy}>
				{mode === 'register' ? t.createAccount : mode === 'login' ? t.logIn : t.account.sendLink}
			</button>
		</form>

		{#if mode === 'forgot' || mode === 'needsEmail'}
			<button class="link back" onclick={() => show('login')}>{t.account.back}</button>
		{/if}
	{/if}
</AccountPage>

<style>
	.actions {
		display: flex;
		flex-direction: column;
		gap: 0.75rem;
	}
	.row {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		justify-content: space-between;
		column-gap: 1rem;
	}
	.back {
		margin-top: 0.5rem;
	}
	/* Along the top edge of the card, out to its sides */
	.tabs {
		display: grid;
		grid-template-columns: 1fr 1fr;
		margin: -1.5rem -1.5rem 1.5rem;
	}
	.tabs button {
		min-height: 3.5rem;
		border: 0;
		border-bottom: 1px solid var(--line);
		border-radius: 0;
		background: var(--bg);
		color: var(--ink-muted);
		font-weight: 600;
	}
	.tabs button + button {
		border-left: 1px solid var(--line);
	}
	.tabs button[aria-pressed='true'] {
		border-bottom-color: transparent;
		background: none;
		box-shadow: inset 0 3px var(--accent);
		color: var(--ink);
	}
	.tabs button:focus-visible {
		outline-offset: -4px;
	}
</style>
