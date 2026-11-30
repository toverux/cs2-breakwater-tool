import { createContext, type RefObject } from 'react';

/**
 * The element of the row a control stands in, which its tooltip opens beside: on the panel's right,
 * level with the row, where the pointer on the control never covers it.
 */
export const RowAnchor = createContext<RefObject<HTMLElement | null> | undefined>(undefined);
