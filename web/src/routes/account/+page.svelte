<script lang="ts">
	import { onMount } from 'svelte';
	import { resolve } from '$app/paths';
	import { changeEmail, deleteAccount, getAccount, type Account } from '#lib/api.ts';
	import AccountPage from '#lib/components/AccountPage.svelte';
	import PasswordField from '#lib/components/PasswordField.svelte';
	import { t } from '#lib/i18n/index.ts';

	/** Undefined until the server has answered. */
	let account = $state<Account | null | undefined>();
	let email = $state('');
	let password = $state('');
	let sentTo = $state('');
	let changeProblem = $state('');

	let deletePassword = $state('');
	let sure = $state(false);
	let deleted = $state(false);
	let deleteProblem = $state('');
	let busy = $state(false);

	onMount(async () => {
		account = await getAccount().catch(() => null);
	});

	async function change(event: SubmitEvent) {
		event.preventDefault();
		busy = true;
		const address = email.trim();
		const answer = await changeEmail(address, password);
		changeProblem = answer.problem ?? '';
		sentTo = answer.data ? address : '';
		password = '';
		busy = false;
	}

	async function remove(event: SubmitEvent) {
		event.preventDefault();
		busy = true;
		const answer = await deleteAccount(deletePassword);
		deleteProblem = answer.problem ?? '';
		deleted = !deleteProblem;
		busy = false;
	}
</script>

<AccountPage title={t.account.title}>
	{#if deleted}
		<p role="status">{t.account.deleted}</p>
		<p><a href={resolve('/')}>{t.backToStart}</a></p>
	{:else if account}
		<p>{account.name}. {account.email ? `${t.account.currentEmail} ${account.email}.` : t.account.noEmail}</p>
		<p><a href={resolve('/play')}>{t.playAs(account.name)}</a></p>

		<h3>{t.account.changeTitle}</h3>
		{#if sentTo}
			<p role="status">{t.account.sentAddress(sentTo)} {t.account.spam}</p>
		{:else}
			<form onsubmit={change}>
				<label for="email">{t.account.newEmail}</label>
				<input id="email" type="email" bind:value={email} required maxlength="254" autocomplete="email" />
				<PasswordField bind:value={password} />
				{#if changeProblem}<p class="problem" role="alert">{changeProblem}</p>{/if}
				<button disabled={busy}>{t.account.change}</button>
			</form>
		{/if}

		<h3>{t.account.passwordTitle}</h3>
		<p>{t.account.passwordBody}</p>

		<h3>{t.account.deleteTitle}</h3>
		<p>{t.account.deleteBody}</p>
		<form onsubmit={remove}>
			<PasswordField bind:value={deletePassword} />
			<label class="tick"><input type="checkbox" bind:checked={sure} required /> {t.account.deleteConfirm(account.name)}</label>
			{#if deleteProblem}<p class="problem" role="alert">{deleteProblem}</p>{/if}
			<button disabled={busy || !sure}>{t.account.delete}</button>
		</form>
	{:else if account === null}
		<p>{t.account.notSignedIn}</p>
		<p><a href={resolve('/')}>{t.backToStart}</a></p>
	{/if}
</AccountPage>
