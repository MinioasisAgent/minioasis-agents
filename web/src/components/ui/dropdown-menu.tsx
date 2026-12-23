import { Menu as MenuPrimitive } from "@base-ui/react/menu";
import { cn } from "@/lib/utils";

// shadcn/ui's DropdownMenu on Base UI (style base-nova), restyled with the
// Minioasis tokens like the open list of a box (BoxParts.tsx). Only the parts
// that Minioasis uses are here. The animations of shadcn/ui are left out, as
// in dialog.tsx.

// The menu is not modal: a click outside closes it and also reaches what
// staff clicked, and the page still scrolls, as with the list of a box.
function DropdownMenu(props: MenuPrimitive.Root.Props) {
  return <MenuPrimitive.Root modal={false} {...props} />;
}

function DropdownMenuTrigger(props: MenuPrimitive.Trigger.Props) {
  return <MenuPrimitive.Trigger data-slot="dropdown-menu-trigger" {...props} />;
}

// The portal draws the menu at the end of the page, so that a container that
// scrolls, such as a table's, does not cut it off.
function DropdownMenuContent({
  className,
  align = "end",
  ...props
}: MenuPrimitive.Popup.Props & Pick<MenuPrimitive.Positioner.Props, "align">) {
  return (
    <MenuPrimitive.Portal>
      <MenuPrimitive.Positioner sideOffset={4} align={align} className="z-50">
        <MenuPrimitive.Popup
          data-slot="dropdown-menu-content"
          className={cn(
            "max-h-(--available-height) min-w-36 overflow-y-auto rounded-md border border-border bg-background py-1 text-body text-foreground shadow-md outline-none",
            className,
          )}
          {...props}
        />
      </MenuPrimitive.Positioner>
    </MenuPrimitive.Portal>
  );
}

function DropdownMenuItem({ className, ...props }: MenuPrimitive.Item.Props) {
  return (
    <MenuPrimitive.Item
      data-slot="dropdown-menu-item"
      className={cn(
        "cursor-default px-3 py-1.5 outline-none select-none data-highlighted:bg-muted",
        className,
      )}
      {...props}
    />
  );
}

export {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
};
