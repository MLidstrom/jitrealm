<script lang="ts">
	import { resolve } from '$app/paths';
	import AccountPage from '#lib/components/AccountPage.svelte';
	import { t } from '#lib/i18n/index.ts';
</script>

<AccountPage title={t.account.privacy}>
	{#each t.privacy as [heading, text] (heading)}
		<h3>{heading}</h3>
		<p>{text}</p>
	{/each}
	<p><a href={resolve('/')}>{t.backToStart}</a></p>
</AccountPage>
