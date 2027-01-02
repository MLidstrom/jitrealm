<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { describeLink, resetPassword } from '#lib/api.ts';
	import AccountPage from '#lib/components/AccountPage.svelte';
	import PasswordField from '#lib/components/PasswordField.svelte';
	import { t } from '#lib/i18n/index.ts';

	let link = $state<{ token: string; name: string } | null>(null);
	let broken = $state('');
	let password = $state('');
	let problem = $state('');
	let busy = $state(false);

	onMount(async () => {
		const token = location.hash.slice(1);
		const { data, problem } = await describeLink(token);
		if (data?.kind === 'password') link = { token, name: data.name };
		else broken = problem ?? t.errors.invalid_link;
	});

	async function submit(event: SubmitEvent) {
		event.preventDefault();
		if (!link) return;
		busy = true;
		const answer = await resetPassword(link.token, password);
		busy = false;
		problem = answer.problem ?? '';
		if (answer.data) await goto(resolve('/play'), { replaceState: true });
	}
</script>

<AccountPage title={broken ? t.account.linkTitle : t.account.resetTitle}>
	{#if broken}
		<p role="alert">{broken}</p>
		<p><a href={resolve('/')}>{t.backToStart}</a></p>
	{:else if link}
		<p>{t.account.resetBody(link.name)}</p>
		<form onsubmit={submit}>
			<PasswordField bind:value={password} label={t.account.newPassword} fresh />
			{#if problem}<p class="problem" role="alert">{problem}</p>{/if}
			<button class="primary" disabled={busy}>{t.account.save}</button>
		</form>
	{:else}
		<p role="status">{t.account.checking}</p>
	{/if}
</AccountPage>
