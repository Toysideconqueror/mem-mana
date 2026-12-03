import { SkeletonList } from "@/components/ui/Skeleton";

/** Shown instantly while the next route's code/data is on its way. */
export default function Loading() {
  return (
    <>
      <div className="cp-route-progress" aria-hidden="true" />
      <SkeletonList count={2} />
    </>
  );
}
