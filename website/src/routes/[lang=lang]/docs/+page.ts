import type { EntryGenerator, PageLoad } from './$types';

export const entries: EntryGenerator = () => [{ lang: 'en' }, { lang: 'id' }];

export const load: PageLoad = ({ params }) => {
	return { lang: params.lang };
};
