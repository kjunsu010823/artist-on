package com.musictycoon.common;

/** Legacy operator grants may reference an item saved with an empty name after trimming. */
public final class ItemNames {
    private ItemNames() {}

    public static String display(String code, String name) {
        return name == null || name.isBlank() ? code : name;
    }
}
