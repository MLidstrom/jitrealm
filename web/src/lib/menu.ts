// What a menu of the menu bar holds.

export interface MenuItem {
	label: string;
	run: () => void;
	disabled?: boolean;
	/** A choice among others in its group */
	radio?: boolean;
	/** Something that is on or off */
	toggle?: boolean;
	checked?: boolean;
	/** The keys that do the same, as in aria-keyshortcuts */
	keys?: string;
}

export interface MenuGroup {
	label?: string;
	items: MenuItem[];
}

export interface Menu {
	label: string;
	groups: MenuGroup[];
}
