<!-- The link in a mail leads here. Nothing happens before the button: some mail programs open links on their own. -->
<script lang="ts">
	import { onMount } from 'svelte';
	import { goto } from '$app/navigation';
	import { resolve } from '$app/paths';
	import { confirmLink, describeLink } from '#lib/api.ts';
	import AccountPage from '#lib/components/AccountPage.svelte';
	import PasswordField from '#lib/components/PasswordField.svelte';
	import { t } from '#lib/i18n/index.ts';

	let link = $state<{ token: string; kind: 'register' | 'address'; name: string } | null>(null);
	let broken = $state('');
	let password = $state('');
	let problem = $state('');
	let busy = $state(false);

	onMount(async () => {
		const token = location.hash.slice(1);
		const { data, problem } = await describeLink(token);
		if (data && data.kind !== 'password') link = { token, kind: data.kind, name: data.name };
		else broken = problem ?? t.errors.invalid_link;
	});

	async function submit(event: SubmitEvent) {
		event.preventDefault();
		if (!link) return;
		busy = true;
		const answer = await confirmLink(link.token, link.kind === 'address' ? password : undefined);
		busy = false;
		problem = answer.problem ?? '';
		// Not back here with the back button: the link is used
		if (answer.data) await goto(resolve('/play'), { replaceState: true });
	}
</script>

<AccountPage title={broken ? t.account.linkTitle : t.account.confirmTitle}>
	{#if broken}
		<p role="alert">{broken}</p>
		<p><a href={resolve('/')}>{t.backToStart}</a></p>
	{:else if link}
		<p>{link.kind === 'register' ? t.account.confirmNew(link.name) : t.account.confirmAddress(link.name)}</p>
		<form onsubmit={submit}>
			{#if link.kind === 'address'}<PasswordField bind:value={password} />{/if}
			{#if problem}<p class="problem" role="alert">{problem}</p>{/if}
			<button class="primary" disabled={busy}>{t.account.confirm}</button>
		</form>
	{:else}
		<p role="status">{t.account.checking}</p>
	{/if}
</AccountPage>
