<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { authenticate, getSession, logOut, type Session } from '#lib/api.ts';
	import InstallButton from '#lib/components/InstallButton.svelte';
	import ThemeSelect from '#lib/components/ThemeSelect.svelte';
	import { t } from '#lib/i18n/index.ts';

	let session = $state<Session | null>(null);
	let mode = $state<'register' | 'login'>('login');
	let name = $state('');
	let password = $state('');
	let rememberMe = $state(false);
	let showPassword = $state(false);
	let problem = $state('');
	let busy = $state(false);

	onMount(async () => {
		session = await getSession().catch(() => ({ authenticated: false }));
	});

	async function submit(event: SubmitEvent) {
		event.preventDefault();
		busy = true;
		problem = (await authenticate(mode, name.trim(), password, rememberMe)) ?? '';
		busy = false;
		if (!problem) await goto(resolve('/play'));
	}

	async function signOut() {
		await logOut();
		session = { authenticated: false };
	}
</script>

<svelte:head><title>{t.name}</title></svelte:head>

<main>
	<header>
		<h1>{t.name}</h1>
		<div class="tools"><InstallButton /> <ThemeSelect /></div>
	</header>

	<h2>{t.headline}</h2>
	<p>{t.tagline}</p>

	<figure>
		<figcaption lang="en">{t.excerptRoom}</figcaption>
		<blockquote lang="en">{t.excerpt}</blockquote>
	</figure>

	{#if session?.authenticated}
		<div class="actions">
			<button class="primary" onclick={() => goto(resolve('/play'))}>{t.playAs(session.name ?? '')}</button>
			<button onclick={signOut}>{t.signOut}</button>
		</div>
	{:else if session}
		<div class="actions">
			<button aria-pressed={mode === 'register'} class={{ chosen: mode === 'register' }} onclick={() => ((mode = 'register'), (problem = ''))}>{t.createAccount}</button>
			<button aria-pressed={mode === 'login'} class={{ chosen: mode === 'login' }} onclick={() => ((mode = 'login'), (problem = ''))}>{t.logIn}</button>
		</div>

		<form onsubmit={submit}>
			<label for="name">{t.playerName}</label>
			<input id="name" type="text" bind:value={name} required maxlength="20" autocomplete="username" autocapitalize="off" spellcheck="false" />
			{#if mode === 'register'}<small>{t.nameHint}</small>{/if}

			<label for="password">{t.password}</label>
			<input id="password" type={showPassword ? 'text' : 'password'} bind:value={password} required maxlength="128" autocomplete={mode === 'register' ? 'new-password' : 'current-password'} />
			{#if mode === 'register'}<small>{t.passwordHint}</small>{/if}

			<label class="remember"><input type="checkbox" bind:checked={showPassword} /> {t.showPassword}</label>
			<label class="remember"><input type="checkbox" bind:checked={rememberMe} /> {t.rememberMe}</label>

			{#if problem}<p class="problem" role="alert">{problem}</p>{/if}

			<button class="primary" disabled={busy}>{mode === 'register' ? t.createAccount : t.logIn}</button>
		</form>
	{/if}
</main>

<style>
	main {
		max-width: 28rem;
		margin: 0 auto;
		padding: 1rem;
	}
	header {
		display: flex;
		justify-content: space-between;
		align-items: center;
		flex-wrap: wrap;
		gap: 0.5rem;
		margin-bottom: 2rem;
	}
	.tools {
		display: flex;
		flex-wrap: wrap;
		gap: 0.5rem;
	}
	figure {
		margin: 1.5rem 0;
		border: 2px solid var(--accent);
		border-radius: 4px;
		background: var(--bg-raised);
		padding: 0.75rem;
	}
	figcaption {
		font-family: var(--font-display);
		font-weight: 600;
		font-size: 1.3rem;
	}
	blockquote {
		margin: 0.5rem 0 0;
		font-family: var(--font-game);
		font-size: 0.875rem;
		color: var(--ink-muted);
	}
	.actions {
		display: flex;
		gap: 0.5rem;
		margin-bottom: 1rem;
	}
	.chosen {
		border: 2px solid var(--accent);
	}
	form {
		display: flex;
		flex-direction: column;
		gap: 0.5rem;
	}
	small {
		color: var(--ink-muted);
	}
	.remember {
		display: flex;
		align-items: center;
		gap: 0.5rem;
		min-height: 44px;
	}
	.problem {
		color: var(--danger);
		margin: 0;
	}
</style>
