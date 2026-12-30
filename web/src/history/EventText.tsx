import {
  AddTitleIcon,
  CheckInIcon,
  CheckOutIcon,
  CopyAddedIcon,
  CopyRemovedIcon,
  FoundIcon,
  LostIcon,
  PutBackIcon,
  RenewIcon,
  TitleRemovedIcon,
  WithdrawnIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import { IconText } from "@/components/IconText";
import type { HistoryKind } from "./answers";

/** The icon of each event (brief 015, part 2, steps 7 and 8). */
const eventIcons: Readonly<Record<HistoryKind, ColourIcon>> = {
  checkedOut: CheckOutIcon,
  returned: CheckInIcon,
  renewed: RenewIcon,
  titleAdded: AddTitleIcon,
  copyAdded: CopyAddedIcon,
  markedLost: LostIcon,
  markedFound: FoundIcon,
  withdrawn: WithdrawnIcon,
  putBack: PutBackIcon,
  copyRemoved: CopyRemovedIcon,
  titleRemoved: TitleRemovedIcon,
};

/** The column "Event" of the page History and of "Today at the desk": the event's icon and its words. */
export function EventText({ kind, text }: { kind: HistoryKind; text: string }) {
  return <IconText icon={eventIcons[kind]} text={text} />;
}
