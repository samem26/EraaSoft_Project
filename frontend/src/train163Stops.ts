export type TrainStop = {
  station: string
  arrival?: string
  departure?: string
  elapsed?: string
  distanceKm?: number
  stopMinutes?: number
  note?: string
  stopsHere?: boolean
}

export const train163Source = 'https://egypttrains.com/trains/163'

export const train163Stops: TrainStop[] = [
  { station: 'أسوان', departure: '12:30 PM', distanceKm: 0 },
  { station: 'بلانة', arrival: '12:58 PM', departure: '01:00 PM', elapsed: '28 د', distanceKm: 33, stopMinutes: 2 },
  { station: 'دراو', arrival: '01:08 PM', departure: '01:10 PM', elapsed: '38 د', distanceKm: 37, stopMinutes: 2 },
  { station: 'كوم امبو', arrival: '01:18 PM', departure: '01:21 PM', elapsed: '48 د', distanceKm: 45, stopMinutes: 3 },
  { station: 'كلابشة', arrival: '01:35 PM', departure: '01:37 PM', elapsed: '1 س و5 د', distanceKm: 61, stopMinutes: 2 },
  { station: 'كاجوج', arrival: '01:42 PM', departure: '01:43 PM', elapsed: '1 س و12 د', distanceKm: 66, stopMinutes: 1 },
  { station: 'سلوا', arrival: '01:52 PM', departure: '01:53 PM', elapsed: '1 س و22 د', distanceKm: 73, stopMinutes: 1 },
  { station: 'ادفو', arrival: '02:17 PM', departure: '02:22 PM', elapsed: '1 س و47 د', distanceKm: 103, stopMinutes: 5 },
  { station: 'المحاميد', arrival: '02:40 PM', departure: '02:41 PM', elapsed: '2 س و10 د', distanceKm: 125, stopMinutes: 1 },
  { station: 'السباعية', arrival: '02:55 PM', departure: '02:57 PM', elapsed: '2 س و25 د', distanceKm: 136, stopMinutes: 2 },
  { station: 'الشراونة', arrival: '03:03 PM', departure: '03:05 PM', elapsed: '2 س و33 د', distanceKm: 140, stopMinutes: 2 },
  { station: 'اسنا', arrival: '03:19 PM', departure: '03:22 PM', elapsed: '2 س و49 د', distanceKm: 155, stopMinutes: 3 },
  { station: 'ارمنت', arrival: '03:48 PM', departure: '03:50 PM', elapsed: '3 س و18 د', distanceKm: 187, stopMinutes: 2 },
  { station: 'الاقصر', arrival: '04:10 PM', departure: '04:25 PM', elapsed: '3 س و40 د', distanceKm: 207, stopMinutes: 15 },
  { station: 'قوص', arrival: '04:51 PM', departure: '04:54 PM', elapsed: '4 س و21 د', distanceKm: 239, stopMinutes: 3 },
  { station: 'قفط', arrival: '05:04 PM', departure: '05:07 PM', elapsed: '4 س و34 د', distanceKm: 249, stopMinutes: 3 },
  { station: 'قنا', arrival: '05:25 PM', departure: '05:30 PM', elapsed: '4 س و55 د', distanceKm: 270, stopMinutes: 5 },
  { station: 'دشنا', arrival: '05:55 PM', departure: '05:56 PM', elapsed: '5 س و25 د', distanceKm: 301, stopMinutes: 1 },
  { station: 'نجع حمادي', arrival: '06:20 PM', departure: '06:25 PM', elapsed: '5 س و50 د', distanceKm: 326, stopMinutes: 5 },
  { station: 'فرشوط', arrival: '06:37 PM', departure: '06:39 PM', elapsed: '6 س و7 د', distanceKm: 334, stopMinutes: 2 },
  { station: 'ابو تشت', arrival: '06:48 PM', departure: '06:50 PM', elapsed: '6 س و18 د', distanceKm: 344, stopMinutes: 2 },
  { station: 'البلينا', arrival: '07:08 PM', departure: '07:10 PM', elapsed: '6 س و38 د', distanceKm: 361, stopMinutes: 2 },
  { station: 'جرجا', arrival: '07:26 PM', departure: '07:28 PM', elapsed: '6 س و56 د', distanceKm: 377, stopMinutes: 2 },
  { station: 'العسيرات', arrival: '07:37 PM', departure: '07:39 PM', elapsed: '7 س و7 د', distanceKm: 387, stopMinutes: 2 },
  { station: 'المنشأة', arrival: '07:48 PM', departure: '07:50 PM', elapsed: '7 س و18 د', distanceKm: 397, stopMinutes: 2 },
  { station: 'سوهاج', arrival: '08:05 PM', departure: '08:10 PM', elapsed: '7 س و35 د', distanceKm: 412, stopMinutes: 5 },
  { station: 'المراغة', arrival: '08:24 PM', departure: '08:25 PM', elapsed: '7 س و54 د', distanceKm: 431, stopMinutes: 1 },
  { station: 'طهطا', arrival: '08:42 PM', departure: '08:44 PM', elapsed: '8 س و12 د', distanceKm: 444, stopMinutes: 2 },
  { station: 'طما', arrival: '08:59 PM', departure: '09:00 PM', elapsed: '8 س و29 د', distanceKm: 461, stopMinutes: 1 },
  { station: 'صدفا', arrival: '09:08 PM', departure: '09:09 PM', elapsed: '8 س و38 د', distanceKm: 469, stopMinutes: 1 },
  { station: 'ابو تيج', arrival: '09:20 PM', departure: '09:22 PM', elapsed: '8 س و50 د', distanceKm: 480, stopMinutes: 2 },
  { station: 'اسيوط', arrival: '09:45 PM', departure: '09:55 PM', elapsed: '9 س و15 د', distanceKm: 504, stopMinutes: 10 },
  { station: 'المنيا', arrival: '11:35 PM', departure: '11:45 PM', elapsed: '11 س و5 د', distanceKm: 632, stopMinutes: 10 },
  { station: 'مغاغة', arrival: '12:33 AM', departure: '12:34 AM', elapsed: '12 س و3 د', distanceKm: 699, stopMinutes: 1 },
  { station: 'بني سويف', arrival: '01:39 AM', departure: '01:43 AM', elapsed: '13 س و9 د', distanceKm: 755, stopMinutes: 4 },
  { station: 'الواسطى', arrival: '02:08 AM', departure: '02:12 AM', elapsed: '13 س و38 د', distanceKm: 787, stopMinutes: 4 },
  { station: 'الجيزة', arrival: '03:15 AM', departure: '03:20 AM', elapsed: '14 س و45 د', distanceKm: 866, stopMinutes: 5 },
  { station: 'بشتيل صعيد مصر', arrival: '03:29 AM', departure: '03:32 AM', elapsed: '14 س و59 د', distanceKm: 872, stopMinutes: 3 },
  { station: 'القاهرة', arrival: '03:45 AM', departure: '04:00 AM', elapsed: '15 س و15 د', distanceKm: 879, stopMinutes: 15 },
  { station: 'بنها', arrival: '04:49 AM', departure: '04:55 AM', elapsed: '16 س و19 د', distanceKm: 924, stopMinutes: 6 },
  { station: 'قويسنا', arrival: '05:06 AM', departure: '05:07 AM', elapsed: '16 س و36 د', distanceKm: 936, stopMinutes: 1 },
  { station: 'بركة السبع', arrival: '05:19 AM', departure: '05:34 AM', elapsed: '16 س و49 د', distanceKm: 947, stopMinutes: 15 },
  { station: 'طنطا', arrival: '05:52 AM', departure: '05:57 AM', elapsed: '17 س و22 د', distanceKm: 965, stopMinutes: 5 },
  { station: 'ايتاي البارود', arrival: '06:28 AM', departure: '06:30 AM', elapsed: '17 س و58 د', distanceKm: 1001, stopMinutes: 2 },
  { station: 'دمنهور', arrival: '06:51 AM', departure: '06:55 AM', elapsed: '18 س و21 د', distanceKm: 1026, stopMinutes: 4 },
  { station: 'سيدي جابر', arrival: '07:36 AM', departure: '07:43 AM', elapsed: '19 س و6 د', distanceKm: 1082, stopMinutes: 7 },
  { station: 'الاسكندرية', arrival: '07:50 AM', elapsed: '19 س و20 د', distanceKm: 1087 },
]
